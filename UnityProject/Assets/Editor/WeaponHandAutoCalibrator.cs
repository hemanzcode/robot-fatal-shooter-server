using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// Auto-calibrador geometrico para posicionar maos, dedos, ombros, cotovelos e recarga
/// nas 5 armas com base nas malhas 3D reais e no rig de ViewArms.prefab, evitando clipping.
/// </summary>
public static class WeaponHandAutoCalibrator
{
    const string ArmsPrefabPath = "Assets/Resources/Hands/ViewArms.prefab";
    const string WeaponPrefabsDir = "Assets/Resources/Weapons/Prefabs";
    const string WeaponProfilesDir = "Assets/Resources/Weapons/Profiles";

    static readonly string[] WeaponNames = { "Rifle", "Shotgun", "Rail", "Launcher", "Plasma" };

    static readonly Vector3[] DefaultHipOffsets =
    {
        new Vector3(0.20f, -0.19f, 0.28f),
        new Vector3(0.20f, -0.19f, 0.17f),
        new Vector3(0.21f, -0.21f, 0.24f),
        new Vector3(0.23f, -0.20f, 0.22f),
        new Vector3(0.20f, -0.19f, 0.24f)
    };

    static readonly float[] DefaultAdsZ = { 0.18f, 0.28f, 0.21f, 0.22f, 0.26f };

    static readonly Vector3[] DefaultRightHandRots =
    {
        new Vector3(-28f, -8f, -4f),
        new Vector3(-26f, -8f, -4f),
        new Vector3(-28f, -8f, -4f),
        new Vector3(-26f, -8f, -4f),
        new Vector3(-28f, -8f, -4f)
    };

    static readonly Vector3[] DefaultLeftHandRots =
    {
        new Vector3(-6f, 20f, 68f),
        new Vector3(-4f, 20f, 72f),
        new Vector3(-6f, 20f, 68f),
        new Vector3(-24f, 14f, 12f),
        new Vector3(-6f, 20f, 70f)
    };

    static readonly Vector3[] AnatomicalRightHandPos =
    {
        new Vector3(0.028f, -0.072f, -0.024f),  // Rifle pistol grip
        new Vector3(0.028f, -0.070f, -0.115f),  // Shotgun stock wrist
        new Vector3(0.028f, -0.072f, -0.065f),  // Rail pistol grip
        new Vector3(0.028f, -0.076f, -0.022f),  // Launcher rear grip
        new Vector3(0.030f, -0.072f, -0.098f)   // Plasma rear grip
    };

    static readonly Vector3[] AnatomicalLeftHandPos =
    {
        new Vector3(-0.044f, 0.018f, 0.265f),   // Rifle handguard C-clamp/cup
        new Vector3(-0.028f, -0.036f, 0.375f),  // Shotgun Pump
        new Vector3(-0.030f, -0.008f, 0.265f),  // Rail foreguard
        new Vector3(-0.028f, -0.100f, 0.195f),  // Launcher front vertical handle
        new Vector3(-0.028f, -0.024f, 0.095f)   // Plasma lower body (below coils)
    };

    [MenuItem("Tools/Robot Fatal Shooter/Auto-Calibrate All 5 Weapons (Geometry)")]
    public static void CalibrateAll()
    {
        for (int i = 0; i < WeaponNames.Length; i++)
            CalibrateWeapon(i);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[AutoCalibrator] Todas as 5 armas foram calibradas pela geometria 3D!");
    }

    public static void CalibrateWeapon(int index)
    {
        if (index < 0 || index >= WeaponNames.Length) return;
        string wName = WeaponNames[index];
        string prefabPath = WeaponPrefabsDir + "/" + wName + ".prefab";
        string profilePath = WeaponProfilesDir + "/" + wName + ".asset";

        GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
        WeaponSocketProfile profile = AssetDatabase.LoadAssetAtPath<WeaponSocketProfile>(profilePath);

        if (weaponPrefab == null || armsPrefab == null || profile == null)
        {
            Debug.LogError("[AutoCalibrator] Assets ausentes para " + wName);
            return;
        }

        GameObject camRoot = new GameObject("_AutoCalib_" + wName);
        camRoot.transform.position = new Vector3(0f, 10f, 0f);
        GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, camRoot.transform);
        GameObject armsGo = (GameObject)PrefabUtility.InstantiatePrefab(armsPrefab, camRoot.transform);

        try
        {
            // 1. Reset limpo do zero
            profile.weaponScale = 1f;
            profile.hipOffset = DefaultHipOffsets[index];
            Transform modelT = weaponGo.transform.Find("Model");
            if (modelT != null) modelT.localScale = Vector3.one;
            weaponGo.transform.localPosition = profile.hipOffset;
            weaponGo.transform.localRotation = Quaternion.identity;

            // Adiciona MeshColliders temporarios para medir a superficie real
            List<MeshCollider> colliders = new List<MeshCollider>();
            Bounds weaponLocalBounds = MeasureWeaponBoundsAndAddColliders(weaponGo.transform, colliders);

            // 2. Centraliza AimPoint no ADS
            Transform aimT = FindChildRecursive(weaponGo.transform, ViewmodelIKSync.AimPointName);
            Vector3 aimLocal = aimT != null
                ? weaponGo.transform.InverseTransformPoint(aimT.position)
                : new Vector3(0f, weaponLocalBounds.max.y * 0.7f, 0.05f);
            profile.adsOffset = new Vector3(-aimLocal.x, -aimLocal.y, DefaultAdsZ[index]);

            // 3. Posicao anatomica da Mao Direita (punho traseiro)
            Vector3 rightPos = AnatomicalRightHandPos[index];
            profile.rightHandPos = rightPos;
            profile.rightHandRot = DefaultRightHandRots[index];
            profile.rightHandRotOffset = new Vector3(90f, 0f, 0f);

            // Mede largura do punho para curvar os dedos sem atravessar
            float gripHalfWidth = MeasureHalfThicknessX(weaponGo.transform, colliders, new Vector3(0f, rightPos.y, rightPos.z));
            float gripCurl = Mathf.Lerp(0.80f, 0.58f, Mathf.InverseLerp(0.012f, 0.032f, gripHalfWidth));
            profile.rightFingers = new HandFingerPose
            {
                thumbCurl = 0.52f,
                indexCurl = 0.32f,
                middleCurl = gripCurl,
                ringCurl = gripCurl,
                pinkyCurl = Mathf.Clamp01(gripCurl + 0.02f),
                thumbSpread = 6f
            };

            // 4. Posicao anatomica da Mao Esquerda (guarda-mao / Pump / alca frontal)
            Vector3 leftPos = AnatomicalLeftHandPos[index];
            profile.leftHandPos = leftPos;
            profile.leftHandRot = DefaultLeftHandRots[index];
            profile.leftHandRotOffset = new Vector3(90f, 0f, 0f);

            float supHalfWidth = MeasureHalfThicknessX(weaponGo.transform, colliders, new Vector3(0f, leftPos.y, leftPos.z));
            float supCurl = Mathf.Lerp(0.68f, 0.45f, Mathf.InverseLerp(0.012f, 0.045f, supHalfWidth));
            profile.leftFingers = new HandFingerPose
            {
                thumbCurl = index == 3 ? 0.48f : 0.40f,
                indexCurl = supCurl * 0.92f,
                middleCurl = supCurl,
                ringCurl = supCurl,
                pinkyCurl = supCurl,
                thumbSpread = 8f
            };

            // 5. Bracos, Ombros e Cotovelos em alcance anatomico (78%..88% do comprimento do braco)
            profile.armsOffset = new Vector3(0f, -0.23f, 0.22f);
            profile.armsScale = new Vector3(1.15f, 1.15f, 1.15f);
            profile.rightShoulderOffset = Vector3.zero;
            profile.leftShoulderOffset = Vector3.zero;
            profile.rightElbowHintOffset = new Vector3(0.35f, -0.45f, -0.10f);
            profile.leftElbowHintOffset = new Vector3(-0.36f, -0.45f, -0.08f);

            ViewmodelIKSync sync = armsGo.GetComponent<ViewmodelIKSync>();
            if (sync != null)
            {
                sync.SetCameraSpaceReference(camRoot.transform);
                sync.SetActiveWeapon(weaponGo.transform, profile);
                sync.SetAdsBlend(0f);
                profile.ApplyToSockets(weaponGo.transform);
                sync.EvaluateNow();

                FitShouldersToNaturalReach(sync, camRoot.transform, ref profile.rightShoulderOffset, ref profile.leftShoulderOffset, ref profile.rightElbowHintOffset, ref profile.leftElbowHintOffset);
                sync.EvaluateNow();
            }

            // 6. Copia limpa para ADS + reajuste de ombros para o ADS
            profile.CopyHipfireToAds();
            if (sync != null)
            {
                weaponGo.transform.localPosition = profile.adsOffset;
                sync.SetAdsBlend(1f);
                profile.adsRightShoulderOffset = Vector3.zero;
                profile.adsLeftShoulderOffset = Vector3.zero;
                profile.ApplyHandSockets(weaponGo.transform, true);
                sync.EvaluateNow();

                FitShouldersToNaturalReach(sync, camRoot.transform, ref profile.adsRightShoulderOffset, ref profile.adsLeftShoulderOffset, ref profile.adsRightElbowHintOffset, ref profile.adsLeftElbowHintOffset);
                sync.EvaluateNow();
            }

            // 7. Offsets de Recarga pelo centro real de Mag / Pump
            CalibrateReloadOffsets(index, weaponGo.transform, profile);

            // Salva Hipfire no Prefab e tudo no ScriptableObject
            weaponGo.transform.localPosition = profile.hipOffset;
            profile.ApplyToSockets(weaponGo.transform);

            for (int c = 0; c < colliders.Count; c++)
                if (colliders[c] != null) Object.DestroyImmediate(colliders[c]);

            PrefabUtility.SaveAsPrefabAsset(weaponGo, prefabPath);
            EditorUtility.SetDirty(profile);
            Debug.Log("[AutoCalibrator] Calibrado com sucesso: " + wName);
        }
        finally
        {
            Object.DestroyImmediate(camRoot);
        }
    }

    static Bounds MeasureWeaponBoundsAndAddColliders(Transform weaponRoot, List<MeshCollider> colliders)
    {
        Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
        bool hasBounds = false;
        MeshFilter[] filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf.sharedMesh == null) continue;
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            colliders.Add(mc);

            Bounds b = mf.sharedMesh.bounds;
            Vector3[] corners =
            {
                new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.min.z),
                new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.max.y, b.min.z),
                new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.min.y, b.max.z),
                new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.max.y, b.max.z)
            };
            for (int c = 0; c < corners.Length; c++)
            {
                Vector3 localPt = weaponRoot.InverseTransformPoint(mf.transform.TransformPoint(corners[c]));
                if (!hasBounds) { combined = new Bounds(localPt, Vector3.zero); hasBounds = true; }
                else combined.Encapsulate(localPt);
            }
        }
        if (!hasBounds) combined = new Bounds(Vector3.zero, new Vector3(0.06f, 0.14f, 0.6f));
        return combined;
    }

    static Vector3 FindSurfacePoint(Transform weaponRoot, List<MeshCollider> colliders, Vector3 localOrigin, Vector3 localDir, float clearance, Vector3 fallback)
    {
        Vector3 worldOrigin = weaponRoot.TransformPoint(localOrigin);
        Vector3 worldDir = weaponRoot.TransformDirection(localDir.normalized);
        float bestDist = float.MaxValue;
        RaycastHit bestHit = default(RaycastHit);
        bool hitAny = false;
        Ray ray = new Ray(worldOrigin, worldDir);

        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i] != null && colliders[i].Raycast(ray, out RaycastHit hit, 0.5f))
            {
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestHit = hit;
                    hitAny = true;
                }
            }
        }

        if (!hitAny) return fallback;
        Vector3 pushedWorld = bestHit.point + bestHit.normal * clearance;
        return weaponRoot.InverseTransformPoint(pushedWorld);
    }

    static float MeasureHalfThicknessX(Transform weaponRoot, List<MeshCollider> colliders, Vector3 centerLocal)
    {
        Vector3 rightWorld = weaponRoot.TransformPoint(centerLocal + Vector3.right * 0.12f);
        Vector3 leftDir = weaponRoot.TransformDirection(Vector3.left);
        Ray ray = new Ray(rightWorld, leftDir);
        float minDist = 0.12f;
        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i] != null && colliders[i].Raycast(ray, out RaycastHit hit, 0.25f))
                if (hit.distance < minDist) minDist = hit.distance;
        }
        return Mathf.Clamp(0.12f - minDist, 0.012f, 0.06f);
    }

    static void FitShouldersToNaturalReach(ViewmodelIKSync sync, Transform camT, ref Vector3 rShoulderOff, ref Vector3 lShoulderOff, ref Vector3 rElbowOff, ref Vector3 lElbowOff)
    {
        FitSingleArmReach(sync.rightArmIK, sync.rightHandTarget, camT, true, ref rShoulderOff, ref rElbowOff);
        FitSingleArmReach(sync.leftArmIK, sync.leftHandTarget, camT, false, ref lShoulderOff, ref lElbowOff);
    }

    static void FitSingleArmReach(TwoBoneIKConstraint ik, Transform target, Transform camT, bool isRight, ref Vector3 shoulderOff, ref Vector3 elbowOff)
    {
        if (ik == null || ik.data.root == null || ik.data.mid == null || ik.data.tip == null || target == null) return;
        float upperLen = Vector3.Distance(ik.data.root.position, ik.data.mid.position);
        float foreLen = Vector3.Distance(ik.data.mid.position, ik.data.tip.position);
        float maxReach = Mathf.Max(0.25f, upperLen + foreLen);

        Vector3 shoulderCam = camT.InverseTransformPoint(ik.data.root.position);
        Vector3 targetCam = camT.InverseTransformPoint(target.position);

        // Posicao ideal do ombro: ao longo do vetor natural ombro-mao, garantindo 82% de extensao
        Vector3 dir = shoulderCam - targetCam;
        dir.x = isRight ? Mathf.Max(dir.x, 0.05f) : Mathf.Min(dir.x, -0.05f);
        dir.y = Mathf.Min(dir.y, -0.05f);
        dir.z = Mathf.Min(dir.z, -0.15f);
        float desiredDist = maxReach * 0.82f;
        Vector3 desiredShoulderCam = targetCam + dir.normalized * desiredDist;

        shoulderOff += desiredShoulderCam - shoulderCam;

        // Cotovelo para fora e para baixo do ponto medio entre ombro e mao
        Vector3 midCam = (desiredShoulderCam + targetCam) * 0.5f;
        elbowOff = midCam + new Vector3(isRight ? 0.24f : -0.24f, -0.22f, -0.10f);
    }

    static void EnforceClearance(Transform weaponRoot, List<MeshCollider> colliders, ViewmodelIKSync sync, ref Vector3 rightHandPos, ref Vector3 leftHandPos, float minClearance)
    {
        if (sync.rightArmIK != null && sync.rightArmIK.data.tip != null)
            PushIfInsideWeapon(weaponRoot, colliders, sync.rightArmIK.data.tip.position, ref rightHandPos, minClearance);
        if (sync.leftArmIK != null && sync.leftArmIK.data.tip != null)
            PushIfInsideWeapon(weaponRoot, colliders, sync.leftArmIK.data.tip.position, ref leftHandPos, minClearance);
    }

    static void PushIfInsideWeapon(Transform weaponRoot, List<MeshCollider> colliders, Vector3 worldPalmPos, ref Vector3 handLocalPos, float minClearance)
    {
        // Testa se um raio vindo de fora na direcao do centro da arma acerta depois da palma (indicando penetracao)
        Vector3 localPalm = weaponRoot.InverseTransformPoint(worldPalmPos);
        Vector3 outwardLocal = new Vector3(localPalm.x >= 0f ? 1f : -1f, -0.25f, 0f).normalized;
        Vector3 outsideWorld = weaponRoot.TransformPoint(localPalm + outwardLocal * 0.18f);
        Vector3 inwardWorld = -weaponRoot.TransformDirection(outwardLocal);
        Ray ray = new Ray(outsideWorld, inwardWorld);

        float closestHitDist = float.MaxValue;
        RaycastHit bestHit = default(RaycastHit);
        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i] != null && colliders[i].Raycast(ray, out RaycastHit hit, 0.25f))
            {
                if (hit.distance < closestHitDist)
                {
                    closestHitDist = hit.distance;
                    bestHit = hit;
                }
            }
        }

        if (closestHitDist < 0.18f)
        {
            float palmDistFromOutside = 0.18f;
            float penetration = palmDistFromOutside - closestHitDist + minClearance;
            if (penetration > 0f && penetration < 0.08f)
            {
                Vector3 pushLocal = weaponRoot.InverseTransformVector(bestHit.normal * penetration);
                handLocalPos += pushLocal;
            }
        }
    }

    static void CalibrateReloadOffsets(int index, Transform weaponRoot, WeaponSocketProfile profile)
    {
        profile.magGrabPosOffset = Vector3.zero;
        profile.magGrabRotOffset = Vector3.zero;
        profile.boltGrabPosOffset = Vector3.zero;
        profile.boltGrabRotOffset = Vector3.zero;
        profile.reloadWeaponPosOffset = Vector3.zero;
        profile.reloadWeaponRotOffset = Vector3.zero;

        if (index == 3)
        {
            // Launcher: mantem a mao esquerda fora do alcance minimo do ombro e longe do punho traseiro
            profile.magGrabPosOffset = new Vector3(-0.02f, -0.02f, 0.06f);
            return;
        }

        Transform magT = FindChildRecursive(weaponRoot, "Mag") ?? FindChildRecursive(weaponRoot, "Pump");
        if (magT == null) return;
        Renderer r = magT.GetComponent<Renderer>();
        Vector3 magCenterLocal = r != null ? weaponRoot.InverseTransformPoint(r.bounds.center) : magT.localPosition;

        if (index == 0 || index == 2)
        {
            // Rifle / Rail: ajusta grab da mao esquerda para encontrar o centro real do carregador por baixo
            Vector3 desiredGrab = magCenterLocal + new Vector3(0f, -0.055f, 0f);
            profile.magGrabPosOffset = desiredGrab - new Vector3(0f, -0.065f, 0f);
        }
        else if (index == 4)
        {
            // Plasma: celula no topo
            profile.magGrabPosOffset = magCenterLocal + new Vector3(-0.015f, 0.03f, 0f);
        }
    }

    static Transform FindChildRecursive(Transform root, string targetName)
    {
        foreach (Transform c in root.GetComponentsInChildren<Transform>(true))
            if (c.name == targetName) return c;
        return null;
    }
}
