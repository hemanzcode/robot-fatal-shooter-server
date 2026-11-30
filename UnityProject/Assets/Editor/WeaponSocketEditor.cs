using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// Construtor automatico e ferramenta visual para configurar ViewArms (TwoBoneIKConstraint),
/// Prefabs de armas padronizados com Sockets (Z+) e perfis ScriptableObject.
/// </summary>
[InitializeOnLoad]
public class WeaponSocketEditor : EditorWindow
{
    static WeaponSocketEditor()
    {
        EditorApplication.delayCall += EnsureGeneratedAssets;
    }

    static void EnsureGeneratedAssets()
    {
        if (Application.isPlaying) return;
        GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
        bool missing = armsPrefab == null;
        if (!missing && (armsPrefab.GetComponentInChildren<OverrideTransform>(true) != null || HasDirtyArmBoneOverrides(armsPrefab)))
        {
            BuildViewArmsPrefab();
            AssetDatabase.SaveAssets();
        }
        if (!missing)
        {
            for (int i = 0; i < WeaponNames.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabsDir + "/" + WeaponNames[i] + ".prefab") == null)
                {
                    missing = true;
                    break;
                }
            }
        }
        if (missing) BuildAllAssets();
    }

    static bool HasDirtyArmBoneOverrides(GameObject armsPrefab)
    {
        if (armsPrefab == null) return false;
        if (armsPrefab.transform.localPosition.sqrMagnitude > 0.0001f) return true;
        PropertyModification[] mods = PrefabUtility.GetPropertyModifications(armsPrefab);
        if (mods == null) return false;
        for (int i = 0; i < mods.Length; i++)
        {
            string p = mods[i].propertyPath;
            if (string.IsNullOrEmpty(p)) continue;
            if ((p.StartsWith("m_LocalRotation.") || p.StartsWith("m_LocalPosition.")) && mods[i].target is Transform t && t != armsPrefab.transform)
                return true;
        }
        return false;
    }

    [MenuItem("Tools/Robot Fatal Shooter/Reset All Finger Poses to Default")]
    public static void ResetAllFingerPoses()
    {
        for (int i = 0; i < WeaponNames.Length; i++)
        {
            WeaponSocketProfile p = AssetDatabase.LoadAssetAtPath<WeaponSocketProfile>(WeaponProfilesDir + "/" + WeaponNames[i] + ".asset");
            if (p == null) continue;
            p.rightFingers = HandFingerPose.DefaultGrip();
            p.leftFingers = HandFingerPose.DefaultSupport();
            p.adsRightFingers = HandFingerPose.DefaultGrip();
            p.adsLeftFingers = HandFingerPose.DefaultSupport();
            EditorUtility.SetDirty(p);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[WeaponSocketEditor] Poses de dedos restauradas para o padrao em todas as 5 armas.");
    }
    const string ArmsModelPath = "Assets/Resources/Hands/ArmsRigged.fbx";
    const string ArmsPrefabPath = "Assets/Resources/Hands/ViewArms.prefab";
    const string WeaponPrefabsDir = "Assets/Resources/Weapons/Prefabs";
    const string WeaponProfilesDir = "Assets/Resources/Weapons/Profiles";

    static readonly string[] WeaponNames = { "Rifle", "Shotgun", "Rail", "Launcher", "Plasma" };

    static readonly Vector3[] DefaultRightPos =
    {
        new Vector3(0.026f, -0.110f, -0.080f),
        new Vector3(0.028f, -0.128f, -0.205f),
        new Vector3(0.024f, -0.112f, -0.112f),
        new Vector3(0.024f, -0.136f, -0.092f),
        new Vector3(0.024f, -0.110f, -0.165f)
    };
    static readonly Vector3[] DefaultRightRot =
    {
        new Vector3(-30f, -8f, -4f),
        new Vector3(-26f, -8f, -4f),
        new Vector3(-28f, -8f, -4f),
        new Vector3(-26f, -8f, -4f),
        new Vector3(-28f, -8f, -4f)
    };
    static readonly Vector3[] DefaultLeftPos =
    {
        new Vector3(-0.022f, -0.008f, 0.175f),
        new Vector3(-0.022f, -0.042f, 0.305f),
        new Vector3(-0.023f, -0.044f, 0.165f),
        new Vector3(-0.024f, -0.138f, 0.115f),
        new Vector3(-0.020f, -0.042f, 0.055f)
    };
    static readonly Vector3[] DefaultLeftRot =
    {
        new Vector3(-4f, 22f, 68f),
        new Vector3(-4f, 22f, 68f),
        new Vector3(-4f, 22f, 68f),
        new Vector3(-24f, 14f, 10f),
        new Vector3(-4f, 22f, 68f)
    };
    static readonly Vector3[] DefaultAimPos =
    {
        new Vector3(0f, 0.085f, 0.05f),
        new Vector3(0f, 0.075f, 0.05f),
        new Vector3(0f, 0.10f, 0.05f),
        new Vector3(0f, 0.08f, 0.05f),
        new Vector3(0f, 0.08f, 0.05f)
    };
    static readonly Vector3[] DefaultHipOffset =
    {
        new Vector3(0.20f, -0.19f, 0.28f),
        new Vector3(0.20f, -0.19f, 0.17f),
        new Vector3(0.21f, -0.21f, 0.24f),
        new Vector3(0.23f, -0.20f, 0.22f),
        new Vector3(0.20f, -0.19f, 0.24f)
    };
    static readonly Vector3[] DefaultAdsOffset =
    {
        new Vector3(0f, -0.125f, 0.135f),
        new Vector3(0f, -0.075f, 0.15f),
        new Vector3(0f, -0.10f, 0.16f),
        new Vector3(0f, -0.10f, 0.16f),
        new Vector3(0f, -0.14f, 0.16f)
    };

    enum HandleTarget { None, RightHand, LeftHand, RightShoulder, LeftShoulder, RightElbow, LeftElbow }
    enum PreviewMode { Hipfire, Ads, Reload }

    int selectedWeapon;
    GameObject previewRoot;
    GameObject previewWeapon;
    GameObject previewArms;
    WeaponSocketProfile currentProfile;
    Vector2 scroll;
    PreviewMode previewMode = PreviewMode.Hipfire;
    bool previewAds => previewMode == PreviewMode.Ads;
    bool previewReload => previewMode == PreviewMode.Reload;
    float reloadScrub;
    HandleTarget activeHandle = HandleTarget.None;
    bool gizmoRotate;
    bool showHandFields;
    bool showFingers = true;
    bool showAdvanced;

    [MenuItem("Tools/Robot Fatal Shooter/Weapon Socket Setup")]
    public static void OpenWindow()
    {
        GetWindow<WeaponSocketEditor>("Weapon Socket Setup");
    }

    [MenuItem("Tools/Robot Fatal Shooter/Build ViewArms & Weapon Prefabs")]
    public static void BuildAllAssets()
    {
        EnsureDir(WeaponPrefabsDir);
        EnsureDir(WeaponProfilesDir);
        BuildViewArmsPrefab();
        for (int i = 0; i < WeaponNames.Length; i++)
            BuildWeaponPrefabAndProfile(i);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        ValidateSetup();
    }

    [MenuItem("Tools/Robot Fatal Shooter/Validate Mobile & IK Setup")]
    public static void ValidateSetup()
    {
        int errors = 0;
        GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
        if (armsPrefab == null)
        {
            Debug.LogError("[Validation] ViewArms.prefab nao encontrado em " + ArmsPrefabPath);
            errors++;
        }
        else
        {
            SkinnedMeshRenderer[] smrs = armsPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length != 1)
            {
                Debug.LogError("[Validation] ViewArms.prefab deve ter exatamente 1 SkinnedMeshRenderer ativo, encontrado: " + smrs.Length);
                errors++;
            }
            RigBuilder rb = armsPrefab.GetComponent<RigBuilder>();
            TwoBoneIKConstraint[] iks = armsPrefab.GetComponentsInChildren<TwoBoneIKConstraint>(true);
            ViewmodelIKSync sync = armsPrefab.GetComponent<ViewmodelIKSync>();
            if (rb == null || iks.Length < 2 || sync == null)
            {
                Debug.LogError("[Validation] ViewArms.prefab sem RigBuilder, 2 TwoBoneIKConstraint ou ViewmodelIKSync.");
                errors++;
            }
            else
            {
                foreach (TwoBoneIKConstraint ik in iks)
                {
                    if (ik.data.root == null || ik.data.mid == null || ik.data.tip == null || ik.data.target == null || ik.data.hint == null)
                    {
                        Debug.LogError("[Validation] TwoBoneIKConstraint incompleto em " + ik.name);
                        errors++;
                    }
                }
            }
        }

        string[] reqSockets = { ViewmodelIKSync.SocketRightName, ViewmodelIKSync.SocketLeftName, ViewmodelIKSync.MuzzlePointName, ViewmodelIKSync.AimPointName };
        for (int i = 0; i < WeaponNames.Length; i++)
        {
            string p = WeaponPrefabsDir + "/" + WeaponNames[i] + ".prefab";
            GameObject wp = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (wp == null)
            {
                Debug.LogError("[Validation] Prefab ausente: " + p);
                errors++;
                continue;
            }
            foreach (string s in reqSockets)
            {
                if (FindChildRecursive(wp.transform, s) == null)
                {
                    Debug.LogError("[Validation] Socket '" + s + "' ausente em " + p);
                    errors++;
                }
            }
        }

        if (errors == 0) Debug.Log("[Validation] Tudo OK! 1 SkinnedMeshRenderer no ViewArms, IK configurado e todos os 5 prefabs com sockets validados.");
    }

    static void BuildViewArmsPrefab()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsModelPath);
        if (fbx == null)
        {
            Debug.LogError("[WeaponSocketEditor] Modelo nao encontrado: " + ArmsModelPath);
            return;
        }

        GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        root.name = "ViewArms";
        try
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                smrs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smrs[i].receiveShadows = false;
                smrs[i].updateWhenOffscreen = true;
            }

            if (root.GetComponent<Animator>() == null) root.AddComponent<Animator>();
            RigBuilder rigBuilder = root.GetComponent<RigBuilder>();
            if (rigBuilder == null) rigBuilder = root.AddComponent<RigBuilder>();

            GameObject rigGo = new GameObject("Rig_Hands");
            rigGo.transform.SetParent(root.transform, false);
            Rig rig = rigGo.AddComponent<Rig>();
            rigBuilder.layers = new List<RigLayer> { new RigLayer(rig, true) };

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            TwoBoneIKConstraint rIK = CreateArmIK(rigGo.transform, "RightArmIK", all, "arm.R", "forearm.R", "hand.R", new Vector3(0.35f, -0.45f, -0.10f), out Transform rTarget, out Transform rHint);
            TwoBoneIKConstraint lIK = CreateArmIK(rigGo.transform, "LeftArmIK", all, "arm.L", "forearm.L", "hand.L", new Vector3(-0.36f, -0.45f, -0.08f), out Transform lTarget, out Transform lHint);

            ViewmodelIKSync sync = root.AddComponent<ViewmodelIKSync>();
            sync.rigBuilder = rigBuilder;
            sync.rightArmIK = rIK;
            sync.leftArmIK = lIK;
            sync.rightHandTarget = rTarget;
            sync.rightElbowHint = rHint;
            sync.leftHandTarget = lTarget;
            sync.leftElbowHint = lHint;
            sync.rightElbowHintCamOffset = new Vector3(0.35f, -0.45f, -0.10f);
            sync.leftElbowHintCamOffset = new Vector3(-0.36f, -0.45f, -0.08f);
            sync.rightHandRotOffset = new Vector3(90f, 0f, 0f);
            sync.leftHandRotOffset = new Vector3(90f, 0f, 0f);
            sync.maxFingerCurlDeg = 65f;
            sync.CacheFingerBones();

            PrefabUtility.SaveAsPrefabAsset(root, ArmsPrefabPath);
        }
        finally
        {
            DestroyImmediate(root);
        }
    }

    static TwoBoneIKConstraint CreateArmIK(Transform rigParent, string name, Transform[] bones, string rootBone, string midBone, string tipBone, Vector3 hintOffset, out Transform target, out Transform hint)
    {
        GameObject ikGo = new GameObject(name);
        ikGo.transform.SetParent(rigParent, false);
        TwoBoneIKConstraint ik = ikGo.AddComponent<TwoBoneIKConstraint>();

        GameObject tGo = new GameObject(name.StartsWith("Right") ? "Target_RightHand" : "Target_LeftHand");
        tGo.transform.SetParent(ikGo.transform, false);
        target = tGo.transform;

        GameObject hGo = new GameObject(name.StartsWith("Right") ? "Hint_RightElbow" : "Hint_LeftElbow");
        hGo.transform.SetParent(ikGo.transform, false);
        hGo.transform.localPosition = hintOffset;
        hint = hGo.transform;

        ik.data.root = FindByName(bones, rootBone);
        ik.data.mid = FindByName(bones, midBone);
        ik.data.tip = FindByName(bones, tipBone);
        ik.data.target = target;
        ik.data.hint = hint;
        ik.data.targetPositionWeight = 1f;
        ik.data.targetRotationWeight = 1f;
        ik.data.hintWeight = 1f;
        ik.data.maintainTargetPositionOffset = false;
        ik.data.maintainTargetRotationOffset = false;
        return ik;
    }

    static void BuildWeaponPrefabAndProfile(int index)
    {
        string wName = WeaponNames[index];
        string profilePath = WeaponProfilesDir + "/" + wName + ".asset";
        WeaponSocketProfile profile = AssetDatabase.LoadAssetAtPath<WeaponSocketProfile>(profilePath);
        if (profile == null)
        {
            profile = CreateInstance<WeaponSocketProfile>();
            profile.weaponName = wName;
            profile.rightHandPos = DefaultRightPos[index];
            profile.rightHandRot = DefaultRightRot[index];
            profile.leftHandPos = DefaultLeftPos[index];
            profile.leftHandRot = DefaultLeftRot[index];
            profile.muzzlePos = WeaponArt.Muzzle[index];
            profile.muzzleRot = Vector3.zero;
            profile.aimPointPos = DefaultAimPos[index];
            profile.aimPointRot = Vector3.zero;
            profile.hipOffset = DefaultHipOffset[index];
            profile.adsOffset = DefaultAdsOffset[index];
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        string srcModelPath = FindWeaponModelPath(wName);
        GameObject srcModel = AssetDatabase.LoadAssetAtPath<GameObject>(srcModelPath);
        if (srcModel == null)
        {
            Debug.LogWarning("[WeaponSocketEditor] Modelo da arma nao encontrado: " + wName);
            return;
        }

        GameObject root = new GameObject(wName);
        try
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(srcModel);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);

            CreateOrUpdateSocket(root.transform, ViewmodelIKSync.SocketRightName, profile.rightHandPos, profile.rightHandRot);
            CreateOrUpdateSocket(root.transform, ViewmodelIKSync.SocketLeftName, profile.leftHandPos, profile.leftHandRot);
            CreateOrUpdateSocket(root.transform, ViewmodelIKSync.MuzzlePointName, profile.muzzlePos, profile.muzzleRot);
            CreateOrUpdateSocket(root.transform, ViewmodelIKSync.AimPointName, profile.aimPointPos, profile.aimPointRot);

            PrefabUtility.SaveAsPrefabAsset(root, WeaponPrefabsDir + "/" + wName + ".prefab");
        }
        finally
        {
            DestroyImmediate(root);
        }
    }

    static string FindWeaponModelPath(string wName)
    {
        string fbx = "Assets/Resources/Weapons/" + wName + ".fbx";
        if (File.Exists(fbx)) return fbx;
        string obj = "Assets/Resources/Weapons/" + wName + ".obj";
        return obj;
    }

    static void CreateOrUpdateSocket(Transform parent, string name, Vector3 pos, Vector3 rot)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            t = go.transform;
        }
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(rot);
    }

    void OnEnable()
    {
        EditorApplication.update += OnEditorUpdate;
        SceneView.duringSceneGui += OnSceneGUI;
        ReacquirePreviewIfPresent();
    }

    void OnSceneGUI(SceneView sv)
    {
        if (previewArms == null) return;
        ViewmodelIKSync sync = previewArms.GetComponent<ViewmodelIKSync>();
        if (sync == null) return;
        Handles.color = Color.cyan;
        if (sync.rightElbowHint != null && sync.rightArmIK != null && sync.rightArmIK.data.mid != null)
        {
            Handles.DrawDottedLine(sync.rightArmIK.data.mid.position, sync.rightElbowHint.position, 4f);
            Handles.SphereHandleCap(0, sync.rightElbowHint.position, Quaternion.identity, 0.04f, EventType.Repaint);
        }
        Handles.color = Color.yellow;
        if (sync.leftElbowHint != null && sync.leftArmIK != null && sync.leftArmIK.data.mid != null)
        {
            Handles.DrawDottedLine(sync.leftArmIK.data.mid.position, sync.leftElbowHint.position, 4f);
            Handles.SphereHandleCap(0, sync.leftElbowHint.position, Quaternion.identity, 0.04f, EventType.Repaint);
        }
        Handles.color = Color.green;
        if (sync.rightArmIK != null && sync.rightArmIK.data.root != null && sync.rightArmIK.data.mid != null)
        {
            Handles.DrawDottedLine(sync.rightArmIK.data.root.position, sync.rightArmIK.data.mid.position, 4f);
            Handles.SphereHandleCap(0, sync.rightArmIK.data.root.position, Quaternion.identity, 0.04f, EventType.Repaint);
        }
        if (sync.leftArmIK != null && sync.leftArmIK.data.root != null && sync.leftArmIK.data.mid != null)
        {
            Handles.DrawDottedLine(sync.leftArmIK.data.root.position, sync.leftArmIK.data.mid.position, 4f);
            Handles.SphereHandleCap(0, sync.leftArmIK.data.root.position, Quaternion.identity, 0.04f, EventType.Repaint);
        }

        if (activeHandle != HandleTarget.None && currentProfile != null && previewRoot != null && previewWeapon != null && previewMode != PreviewMode.Reload)
        {
            Transform camT = previewRoot.transform;
            if (activeHandle == HandleTarget.RightHand || activeHandle == HandleTarget.LeftHand)
            {
                bool isRight = activeHandle == HandleTarget.RightHand;
                Vector3 localPos = GetActiveHandPos(isRight);
                Vector3 localRot = GetActiveHandRot(isRight);
                Vector3 worldPos = previewWeapon.transform.TransformPoint(localPos);
                Quaternion worldRot = previewWeapon.transform.rotation * Quaternion.Euler(localRot);

                Handles.color = new Color(1f, 0.35f, 0.85f);
                Handles.SphereHandleCap(0, worldPos, Quaternion.identity, 0.025f, EventType.Repaint);

                EditorGUI.BeginChangeCheck();
                if (!gizmoRotate)
                {
                    Vector3 newPos = Handles.PositionHandle(worldPos, previewWeapon.transform.rotation);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(currentProfile, "Move Hand");
                        SetActiveHandPos(isRight, previewWeapon.transform.InverseTransformPoint(newPos));
                        currentProfile.ApplyHandSockets(previewWeapon.transform, previewAds);
                        EditorUtility.SetDirty(currentProfile);
                        SyncPreviewNow(true);
                        Repaint();
                    }
                }
                else
                {
                    Quaternion newRot = Handles.RotationHandle(worldRot, worldPos);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(currentProfile, "Rotate Hand");
                        Quaternion localQ = Quaternion.Inverse(previewWeapon.transform.rotation) * newRot;
                        SetActiveHandRot(isRight, localQ.eulerAngles);
                        currentProfile.ApplyHandSockets(previewWeapon.transform, previewAds);
                        EditorUtility.SetDirty(currentProfile);
                        SyncPreviewNow(true);
                        Repaint();
                    }
                }
            }
            else if (activeHandle == HandleTarget.RightShoulder || activeHandle == HandleTarget.LeftShoulder)
            {
                bool isRight = activeHandle == HandleTarget.RightShoulder;
                Transform bone = isRight
                    ? (sync.rightArmIK != null ? sync.rightArmIK.data.root : null)
                    : (sync.leftArmIK != null ? sync.leftArmIK.data.root : null);
                if (bone != null)
                {
                    Vector3 baseLocal = isRight ? sync.RightShoulderBaseLocalPos : sync.LeftShoulderBaseLocalPos;
                    Vector3 baseWorld = bone.parent != null ? bone.parent.TransformPoint(baseLocal) : bone.position;
                    Vector3 curOffset = GetActiveShoulderOffset(isRight);
                    Vector3 handlePos = baseWorld + camT.TransformVector(curOffset);

                    EditorGUI.BeginChangeCheck();
                    Vector3 newPos = Handles.PositionHandle(handlePos, camT.rotation);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(currentProfile, "Move Shoulder");
                        SetActiveShoulderOffset(isRight, camT.InverseTransformVector(newPos - baseWorld));
                        EditorUtility.SetDirty(currentProfile);
                        SyncPreviewNow(true);
                        Repaint();
                    }
                }
            }
            else if (activeHandle == HandleTarget.RightElbow || activeHandle == HandleTarget.LeftElbow)
            {
                bool isRight = activeHandle == HandleTarget.RightElbow;
                Vector3 curOffset = GetActiveElbowOffset(isRight);
                Vector3 handlePos = camT.TransformPoint(curOffset);

                EditorGUI.BeginChangeCheck();
                Vector3 newPos = Handles.PositionHandle(handlePos, camT.rotation);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(currentProfile, "Move Elbow Hint");
                    SetActiveElbowOffset(isRight, camT.InverseTransformPoint(newPos));
                    EditorUtility.SetDirty(currentProfile);
                    SyncPreviewNow(true);
                    Repaint();
                }
            }
        }
    }

    Vector3 GetActiveHandPos(bool isRight)
    {
        if (previewAds) return isRight ? currentProfile.adsRightHandPos : currentProfile.adsLeftHandPos;
        return isRight ? currentProfile.rightHandPos : currentProfile.leftHandPos;
    }

    void SetActiveHandPos(bool isRight, Vector3 val)
    {
        if (previewAds)
        {
            if (isRight) currentProfile.adsRightHandPos = val;
            else currentProfile.adsLeftHandPos = val;
        }
        else
        {
            if (isRight) currentProfile.rightHandPos = val;
            else currentProfile.leftHandPos = val;
        }
    }

    Vector3 GetActiveHandRot(bool isRight)
    {
        if (previewAds) return isRight ? currentProfile.adsRightHandRot : currentProfile.adsLeftHandRot;
        return isRight ? currentProfile.rightHandRot : currentProfile.leftHandRot;
    }

    void SetActiveHandRot(bool isRight, Vector3 val)
    {
        if (previewAds)
        {
            if (isRight) currentProfile.adsRightHandRot = val;
            else currentProfile.adsLeftHandRot = val;
        }
        else
        {
            if (isRight) currentProfile.rightHandRot = val;
            else currentProfile.leftHandRot = val;
        }
    }

    Vector3 GetActiveShoulderOffset(bool isRight)
    {
        if (previewAds) return isRight ? currentProfile.adsRightShoulderOffset : currentProfile.adsLeftShoulderOffset;
        return isRight ? currentProfile.rightShoulderOffset : currentProfile.leftShoulderOffset;
    }

    void SetActiveShoulderOffset(bool isRight, Vector3 val)
    {
        if (previewAds)
        {
            if (isRight) currentProfile.adsRightShoulderOffset = val;
            else currentProfile.adsLeftShoulderOffset = val;
        }
        else
        {
            if (isRight) currentProfile.rightShoulderOffset = val;
            else currentProfile.leftShoulderOffset = val;
        }
    }

    Vector3 GetActiveElbowOffset(bool isRight)
    {
        if (previewAds) return isRight ? currentProfile.adsRightElbowHintOffset : currentProfile.adsLeftElbowHintOffset;
        return isRight ? currentProfile.rightElbowHintOffset : currentProfile.leftElbowHintOffset;
    }

    void SetActiveElbowOffset(bool isRight, Vector3 val)
    {
        if (previewAds)
        {
            if (isRight) currentProfile.adsRightElbowHintOffset = val;
            else currentProfile.adsLeftElbowHintOffset = val;
        }
        else
        {
            if (isRight) currentProfile.rightElbowHintOffset = val;
            else currentProfile.leftElbowHintOffset = val;
        }
    }

    void ReacquirePreviewIfPresent()
    {
        if (previewRoot != null) return;
        GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name.StartsWith("_ViewmodelPreview_"))
            {
                previewRoot = roots[i];
                ViewmodelIKSync sync = previewRoot.GetComponentInChildren<ViewmodelIKSync>(true);
                previewArms = sync != null ? sync.gameObject : null;
                for (int c = 0; c < previewRoot.transform.childCount; c++)
                {
                    Transform ch = previewRoot.transform.GetChild(c);
                    if (previewArms == null || ch.gameObject != previewArms)
                    {
                        previewWeapon = ch.gameObject;
                        break;
                    }
                }
                string wName = previewRoot.name.Replace("_ViewmodelPreview_", "");
                int idx = System.Array.IndexOf(WeaponNames, wName);
                if (idx >= 0) selectedWeapon = idx;
                currentProfile = AssetDatabase.LoadAssetAtPath<WeaponSocketProfile>(WeaponProfilesDir + "/" + wName + ".asset");
                break;
            }
        }
    }

    void OnEditorUpdate()
    {
        if (Application.isPlaying || previewArms == null || previewWeapon == null) return;
        SyncPreviewNow();
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Ajuste de Maos & Arma (Viewmodel)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        int newWeapon = EditorGUILayout.Popup(selectedWeapon, WeaponNames, GUILayout.Width(120));
        if (newWeapon != selectedWeapon)
        {
            selectedWeapon = newWeapon;
            if (previewRoot != null) SpawnPreview();
        }
        if (GUILayout.Button("Spawn Preview")) SpawnPreview();
        if (GUILayout.Button("Limpar", GUILayout.Width(65))) ClearPreview();
        if (previewRoot != null && GUILayout.Button("Focar Camera", GUILayout.Width(95)))
        {
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.AlignViewToObject(previewRoot.transform);
                SceneView.lastActiveSceneView.Repaint();
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Auto-Calibrar Arma Atual"))
        {
            WeaponHandAutoCalibrator.CalibrateWeapon(selectedWeapon);
            AssetDatabase.SaveAssets();
            if (previewRoot != null) SpawnPreview();
        }
        if (GUILayout.Button("Auto-Calibrar Todas (5)"))
        {
            WeaponHandAutoCalibrator.CalibrateAll();
            if (previewRoot != null) SpawnPreview();
        }
        EditorGUILayout.EndHorizontal();

        if (previewRoot != null && previewWeapon != null && previewArms != null)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            PreviewMode newMode = previewMode;
            if (GUILayout.Toggle(previewMode == PreviewMode.Hipfire, "Hipfire", "Button") && previewMode != PreviewMode.Hipfire) newMode = PreviewMode.Hipfire;
            if (GUILayout.Toggle(previewMode == PreviewMode.Ads, "ADS (Mira)", "Button") && previewMode != PreviewMode.Ads) newMode = PreviewMode.Ads;
            if (GUILayout.Toggle(previewMode == PreviewMode.Reload, "Recarga", "Button") && previewMode != PreviewMode.Reload) newMode = PreviewMode.Reload;
            if (newMode != previewMode)
            {
                previewMode = newMode;
                if (previewMode == PreviewMode.Reload) activeHandle = HandleTarget.None;
                if (currentProfile != null && previewWeapon != null)
                    currentProfile.ApplyHandSockets(previewWeapon.transform, previewMode == PreviewMode.Ads);
                SyncPreviewNow(true);
            }
            EditorGUILayout.EndHorizontal();

            if (previewMode != PreviewMode.Reload)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Gizmo na Cena:", GUILayout.Width(95));
                if (GUILayout.Toggle(!gizmoRotate, "Mover", "Button", GUILayout.Width(65))) gizmoRotate = false;
                if (GUILayout.Toggle(gizmoRotate, "Rotacionar", "Button", GUILayout.Width(80))) gizmoRotate = true;
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                HandleTargetButton(HandleTarget.RightHand, "Mao Direita");
                HandleTargetButton(HandleTarget.LeftHand, "Mao Esquerda");
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                HandleTargetButton(HandleTarget.RightShoulder, "Ombro Direito");
                HandleTargetButton(HandleTarget.LeftShoulder, "Ombro Esquerdo");
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                HandleTargetButton(HandleTarget.RightElbow, "Cotovelo Direito");
                HandleTargetButton(HandleTarget.LeftElbow, "Cotovelo Esquerdo");
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.Space(4);
                reloadScrub = EditorGUILayout.Slider("Progresso Recarga (t)", reloadScrub, 0f, 1f);
            }
        }

        if (currentProfile != null)
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            SerializedObject so = new SerializedObject(currentProfile);
            so.Update();

            if (previewMode == PreviewMode.Hipfire)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Posicao da Arma (Hipfire)", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(so.FindProperty("hipOffset"), new GUIContent("Posicao na Tela"));
                EditorGUILayout.PropertyField(so.FindProperty("weaponScale"), new GUIContent("Tamanho da Arma"));

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Ombros & Cotovelos (Hipfire)", EditorStyles.boldLabel);
                DrawVec3Sliders(so.FindProperty("rightShoulderOffset"), "Ombro Direito (m)", 0.50f);
                DrawVec3Sliders(so.FindProperty("leftShoulderOffset"), "Ombro Esquerdo (m)", 0.50f);
                if (GUILayout.Button("Espelhar Ombro D -> E"))
                {
                    Vector3 r = so.FindProperty("rightShoulderOffset").vector3Value;
                    so.FindProperty("leftShoulderOffset").vector3Value = new Vector3(-r.x, r.y, r.z);
                }
                DrawVec3Sliders(so.FindProperty("rightElbowHintOffset"), "Cotovelo Direito (m)", 1.00f);
                DrawVec3Sliders(so.FindProperty("leftElbowHintOffset"), "Cotovelo Esquerdo (m)", 1.00f);

                showHandFields = EditorGUILayout.Foldout(showHandFields, "Ajuste Fino das Maos (Numerico)", true);
                if (showHandFields)
                {
                    EditorGUILayout.PropertyField(so.FindProperty("rightHandPos"), new GUIContent("Mao Dir. Pos"));
                    EditorGUILayout.PropertyField(so.FindProperty("rightHandRot"), new GUIContent("Mao Dir. Rot"));
                    EditorGUILayout.PropertyField(so.FindProperty("leftHandPos"), new GUIContent("Mao Esq. Pos"));
                    EditorGUILayout.PropertyField(so.FindProperty("leftHandRot"), new GUIContent("Mao Esq. Rot"));
                }

                showFingers = EditorGUILayout.Foldout(showFingers, "Dedos (Hipfire)", true);
                if (showFingers)
                {
                    if (GUILayout.Button("Resetar Dedos Padrao (Hipfire)"))
                    {
                        Undo.RecordObject(currentProfile, "Resetar Dedos Hipfire");
                        currentProfile.rightFingers = HandFingerPose.DefaultGrip();
                        currentProfile.leftFingers = HandFingerPose.DefaultSupport();
                        EditorUtility.SetDirty(currentProfile);
                        so.Update();
                        SyncPreviewNow(true);
                    }
                    DrawHandFingers(so.FindProperty("rightFingers"), "Dedos Mao Direita");
                    DrawHandFingers(so.FindProperty("leftFingers"), "Dedos Mao Esquerda");
                }
            }
            else if (previewMode == PreviewMode.Ads)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Posicao da Arma (ADS / Mira)", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(so.FindProperty("adsOffset"), new GUIContent("Posicao na Mira"));
                EditorGUILayout.BeginHorizontal();
                if (previewWeapon != null && GUILayout.Button("Centralizar Mira (AimPoint)"))
                {
                    Transform aimT = FindChildRecursive(previewWeapon.transform, ViewmodelIKSync.AimPointName);
                    if (aimT != null)
                    {
                        Vector3 aimLocal = previewWeapon.transform.InverseTransformPoint(aimT.position);
                        Undo.RecordObject(currentProfile, "Centralizar AimPoint na Mira");
                        Vector3 oldAdsOffset = currentProfile.adsOffset;
                        Vector3 newAdsOffset = new Vector3(-aimLocal.x, -aimLocal.y, oldAdsOffset.z);
                        Vector3 delta = newAdsOffset - oldAdsOffset;
                        currentProfile.adsOffset = newAdsOffset;
                        // Translada bracos e hints pelo mesmo delta para preservar maos, dedos e dobra dos bracos.
                        currentProfile.adsArmsOffset += delta;
                        currentProfile.adsRightElbowHintOffset += delta;
                        currentProfile.adsLeftElbowHintOffset += delta;
                        EditorUtility.SetDirty(currentProfile);
                        so.Update();
                        SyncPreviewNow(true);
                    }
                    else
                    {
                        Debug.LogWarning("[WeaponSocketEditor] Socket AimPoint nao encontrado na arma.");
                    }
                }
                if (GUILayout.Button("Copiar Pose Hipfire -> ADS"))
                {
                    Undo.RecordObject(currentProfile, "Copiar Pose Hipfire para ADS");
                    currentProfile.CopyHipfireToAds();
                    if (previewWeapon != null) currentProfile.ApplyHandSockets(previewWeapon.transform, true);
                    EditorUtility.SetDirty(currentProfile);
                    so.Update();
                    SyncPreviewNow(true);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.PropertyField(so.FindProperty("weaponScale"), new GUIContent("Tamanho da Arma"));

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Ombros & Cotovelos (ADS)", EditorStyles.boldLabel);
                DrawVec3Sliders(so.FindProperty("adsRightShoulderOffset"), "Ombro Direito ADS (m)", 0.50f);
                DrawVec3Sliders(so.FindProperty("adsLeftShoulderOffset"), "Ombro Esquerdo ADS (m)", 0.50f);
                if (GUILayout.Button("Espelhar Ombro D -> E"))
                {
                    Vector3 r = so.FindProperty("adsRightShoulderOffset").vector3Value;
                    so.FindProperty("adsLeftShoulderOffset").vector3Value = new Vector3(-r.x, r.y, r.z);
                }
                DrawVec3Sliders(so.FindProperty("adsRightElbowHintOffset"), "Cotovelo Direito ADS (m)", 1.00f);
                DrawVec3Sliders(so.FindProperty("adsLeftElbowHintOffset"), "Cotovelo Esquerdo ADS (m)", 1.00f);

                showHandFields = EditorGUILayout.Foldout(showHandFields, "Ajuste Fino das Maos ADS (Numerico)", true);
                if (showHandFields)
                {
                    EditorGUILayout.PropertyField(so.FindProperty("adsRightHandPos"), new GUIContent("Mao Dir. Pos"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsRightHandRot"), new GUIContent("Mao Dir. Rot"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsLeftHandPos"), new GUIContent("Mao Esq. Pos"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsLeftHandRot"), new GUIContent("Mao Esq. Rot"));
                }

                showFingers = EditorGUILayout.Foldout(showFingers, "Dedos (ADS)", true);
                if (showFingers)
                {
                    if (GUILayout.Button("Resetar Dedos Padrao (ADS)"))
                    {
                        Undo.RecordObject(currentProfile, "Resetar Dedos ADS");
                        currentProfile.adsRightFingers = HandFingerPose.DefaultGrip();
                        currentProfile.adsLeftFingers = HandFingerPose.DefaultSupport();
                        EditorUtility.SetDirty(currentProfile);
                        so.Update();
                        SyncPreviewNow(true);
                    }
                    DrawHandFingers(so.FindProperty("adsRightFingers"), "Dedos Mao Direita");
                    DrawHandFingers(so.FindProperty("adsLeftFingers"), "Dedos Mao Esquerda");
                }
            }
            else
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Ajustes Finos de Recarga", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(so.FindProperty("magGrabPosOffset"));
                EditorGUILayout.PropertyField(so.FindProperty("magGrabRotOffset"));
                EditorGUILayout.PropertyField(so.FindProperty("boltGrabPosOffset"));
                EditorGUILayout.PropertyField(so.FindProperty("boltGrabRotOffset"));
                EditorGUILayout.PropertyField(so.FindProperty("reloadWeaponPosOffset"));
                EditorGUILayout.PropertyField(so.FindProperty("reloadWeaponRotOffset"));
            }

            EditorGUILayout.Space(6);
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Avancado (Offsets de Bracos, Pulso & Prefabs)", true);
            if (showAdvanced)
            {
                if (previewMode == PreviewMode.Hipfire)
                {
                    EditorGUILayout.PropertyField(so.FindProperty("armsOffset"));
                    EditorGUILayout.PropertyField(so.FindProperty("armsScale"));
                    EditorGUILayout.PropertyField(so.FindProperty("rightHandRotOffset"));
                    EditorGUILayout.PropertyField(so.FindProperty("leftHandRotOffset"));
                }
                else if (previewMode == PreviewMode.Ads)
                {
                    EditorGUILayout.PropertyField(so.FindProperty("adsArmsOffset"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsArmsScale"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsRightHandRotOffset"));
                    EditorGUILayout.PropertyField(so.FindProperty("adsLeftHandRotOffset"));
                }

                if (previewArms != null)
                {
                    ViewmodelIKSync sync = previewArms.GetComponent<ViewmodelIKSync>();
                    if (sync != null)
                    {
                        EditorGUI.BeginChangeCheck();
                        sync.maxFingerCurlDeg = EditorGUILayout.Slider("Max Finger Curl (Deg)", sync.maxFingerCurlDeg, 10f, 95f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            EditorUtility.SetDirty(sync);
                            SyncPreviewNow(true);
                        }
                    }
                }

                if (previewWeapon != null)
                {
                    EditorGUILayout.BeginHorizontal();
                    SelectSocketButton(previewWeapon.transform, ViewmodelIKSync.AimPointName, "Selecionar AimPoint");
                    SelectSocketButton(previewWeapon.transform, ViewmodelIKSync.MuzzlePointName, "Selecionar MuzzlePoint");
                    if (previewArms != null && GUILayout.Button("Selecionar ViewArms"))
                    {
                        activeHandle = HandleTarget.None;
                        Selection.activeGameObject = previewArms;
                        Tools.current = Tool.Move;
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Rebuild All Prefabs")) BuildAllAssets();
                if (GUILayout.Button("Validar Setup")) ValidateSetup();
                if (GUILayout.Button("Resetar (" + (previewAds ? "ADS" : "Hipfire") + ")"))
                {
                    currentProfile.weaponScale = 1f;
                    if (!previewAds)
                    {
                        currentProfile.armsOffset = new Vector3(0f, -0.23f, 0.22f);
                        currentProfile.armsScale = new Vector3(1.14f, 1.14f, 1.22f);
                        currentProfile.rightShoulderOffset = Vector3.zero;
                        currentProfile.leftShoulderOffset = Vector3.zero;
                        currentProfile.rightElbowHintOffset = new Vector3(0.35f, -0.45f, -0.10f);
                        currentProfile.leftElbowHintOffset = new Vector3(-0.36f, -0.45f, -0.08f);
                    }
                    else
                    {
                        currentProfile.adsArmsOffset = currentProfile.armsOffset + (currentProfile.adsOffset - currentProfile.hipOffset);
                        currentProfile.adsArmsScale = new Vector3(1.14f, 1.14f, 1.22f);
                        currentProfile.adsRightShoulderOffset = Vector3.zero;
                        currentProfile.adsLeftShoulderOffset = Vector3.zero;
                        currentProfile.adsRightElbowHintOffset = new Vector3(0.35f, -0.45f, -0.10f);
                        currentProfile.adsLeftElbowHintOffset = new Vector3(-0.36f, -0.45f, -0.08f);
                    }
                    EditorUtility.SetDirty(currentProfile);
                    SyncPreviewNow(true);
                }
                EditorGUILayout.EndHorizontal();
            }

            if (so.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(currentProfile);
                if (previewWeapon != null) currentProfile.ApplyHandSockets(previewWeapon.transform, previewAds);
                SyncPreviewNow(true);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(4);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.45f, 0.9f, 0.55f);
            if (GUILayout.Button("Salvar Tudo (Prefab + Profile + ViewArms)", GUILayout.Height(30)))
            {
                SavePreviewToProfile();
                SavePreviewToPrefab();
                SaveViewArmsConfig();
                SyncPreviewNow(true);
            }
            GUI.backgroundColor = prevBg;
        }
    }

    void SelectSocketButton(Transform root, string childName, string label)
    {
        if (GUILayout.Button(label))
        {
            activeHandle = HandleTarget.None;
            Transform t = FindChildRecursive(root, childName);
            if (t != null)
            {
                Selection.activeGameObject = t.gameObject;
                Tools.current = Tool.Move;
            }
            else
            {
                Debug.LogWarning("[WeaponSocketEditor] Objeto nao encontrado: " + childName);
            }
        }
    }

    void HandleTargetButton(HandleTarget target, string label)
    {
        bool isActive = activeHandle == target;
        Color prevBg = GUI.backgroundColor;
        if (isActive) GUI.backgroundColor = new Color(0.45f, 0.85f, 1f);
        if (GUILayout.Button(label))
        {
            activeHandle = isActive ? HandleTarget.None : target;
            if (activeHandle != HandleTarget.None) Selection.activeGameObject = null;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = prevBg;
    }

    static void DrawHandFingers(SerializedProperty fingerProp, string label)
    {
        if (fingerProp == null) return;
        EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("thumbCurl"), new GUIContent("Polegar Fechar"));
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("thumbSpread"), new GUIContent("Polegar Abrir"));
        SerializedProperty baseRot = fingerProp.FindPropertyRelative("thumbBaseRot");
        if (baseRot != null)
        {
            Vector3 r = baseRot.vector3Value;
            r.x = EditorGUILayout.Slider("Base Polegar Pitch", r.x, -60f, 60f);
            r.y = EditorGUILayout.Slider("Base Polegar Yaw", r.y, -60f, 60f);
            r.z = EditorGUILayout.Slider("Base Polegar Roll", r.z, -60f, 60f);
            baseRot.vector3Value = r;
        }
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("indexCurl"), new GUIContent("Indicador"));
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("middleCurl"), new GUIContent("Medio"));
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("ringCurl"), new GUIContent("Anelar"));
        EditorGUILayout.PropertyField(fingerProp.FindPropertyRelative("pinkyCurl"), new GUIContent("Mindinho"));
        EditorGUI.indentLevel--;
    }

    static void DrawVec3Sliders(SerializedProperty prop, string label, float range)
    {
        Vector3 v = prop.vector3Value;
        EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        EditorGUI.indentLevel++;
        v.x = EditorGUILayout.Slider("X (Esq / Dir)", v.x, -range, range);
        v.y = EditorGUILayout.Slider("Y (Baixo / Cima)", v.y, -range, range);
        v.z = EditorGUILayout.Slider("Z (Tras / Frente)", v.z, -range, range);
        EditorGUI.indentLevel--;
        prop.vector3Value = v;
    }

    void SpawnPreview()
    {
        ClearPreview();
        string wName = WeaponNames[selectedWeapon];
        GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabsDir + "/" + wName + ".prefab");
        GameObject armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
        currentProfile = AssetDatabase.LoadAssetAtPath<WeaponSocketProfile>(WeaponProfilesDir + "/" + wName + ".asset");
        if (weaponPrefab == null || armsPrefab == null)
        {
            Debug.LogWarning("[WeaponSocketEditor] Execute 'Build All Prefabs & IK' primeiro.");
            return;
        }

        previewRoot = new GameObject("_ViewmodelPreview_" + wName);
        previewRoot.transform.position = new Vector3(0f, 2.0f, 0f);
        Camera previewCam = previewRoot.AddComponent<Camera>();
        previewCam.fieldOfView = 62f;
        previewCam.nearClipPlane = 0.03f;
        previewCam.depth = 10;

        previewWeapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, previewRoot.transform);
        if (currentProfile != null)
        {
            previewWeapon.transform.localPosition = previewAds ? currentProfile.adsOffset : currentProfile.hipOffset;
            currentProfile.ApplyHandSockets(previewWeapon.transform, previewMode == PreviewMode.Ads);
            Transform scaleT = previewWeapon.transform.Find("Model") ?? previewWeapon.transform;
            scaleT.localScale = Vector3.one * Mathf.Max(0.1f, currentProfile.weaponScale);
        }
        previewArms = (GameObject)PrefabUtility.InstantiatePrefab(armsPrefab, previewRoot.transform);
        previewArms.transform.localPosition = currentProfile != null ? (previewAds ? currentProfile.adsArmsOffset : currentProfile.armsOffset) : new Vector3(0f, -0.23f, 0.22f);
        previewArms.transform.localScale = currentProfile != null ? currentProfile.armsScale : new Vector3(1.14f, 1.14f, 1.22f);
        SyncPreviewNow(true);
        activeHandle = HandleTarget.RightHand;
        Selection.activeGameObject = null;
    }

    void SyncPreviewNow(bool skipCapture = false)
    {
        if (previewArms == null || previewWeapon == null) return;
        if (currentProfile != null)
        {
            Transform scaleT = previewWeapon.transform.Find("Model") ?? previewWeapon.transform;
            scaleT.localScale = Vector3.one * Mathf.Max(0.1f, currentProfile.weaponScale);
        }
        Vector3 basePos = currentProfile != null ? (previewAds ? currentProfile.adsOffset : currentProfile.hipOffset) : Vector3.zero;
        ViewmodelIKSync sync = previewArms.GetComponent<ViewmodelIKSync>();
        if (sync != null)
        {
            Transform camT = previewRoot != null ? previewRoot.transform : null;
            if (!skipCapture && currentProfile != null && camT != null && previewMode != PreviewMode.Reload)
            {
                currentProfile.CaptureHandSockets(previewWeapon.transform, previewMode == PreviewMode.Ads);
                Transform sel = Selection.activeTransform;
                if (sel != null && sel == previewWeapon.transform)
                {
                    if (previewMode == PreviewMode.Ads) currentProfile.adsOffset = previewWeapon.transform.localPosition;
                    else currentProfile.hipOffset = previewWeapon.transform.localPosition;
                    basePos = previewWeapon.transform.localPosition;
                    EditorUtility.SetDirty(currentProfile);
                }
                else if (sel != null && sel == previewArms.transform)
                {
                    if (previewMode == PreviewMode.Ads)
                    {
                        currentProfile.adsArmsOffset = previewArms.transform.localPosition;
                        currentProfile.adsArmsScale = previewArms.transform.localScale;
                    }
                    else
                    {
                        currentProfile.armsOffset = previewArms.transform.localPosition;
                        currentProfile.armsScale = previewArms.transform.localScale;
                    }
                    EditorUtility.SetDirty(currentProfile);
                }
            }

            sync.SetCameraSpaceReference(camT);
            sync.SetActiveWeapon(previewWeapon.transform, currentProfile);
            sync.SetAdsBlend(previewAds ? 1f : 0f);
            if (previewReload)
            {
                ViewHands.EvaluateReloadPreview(selectedWeapon, reloadScrub, currentProfile, out Vector3 lPos, out Quaternion lRot, out Vector3 rPos, out Quaternion rRot, out Vector3 dPos, out Vector3 dRot);
                previewWeapon.transform.localPosition = basePos + dPos;
                previewWeapon.transform.localRotation = Quaternion.Euler(dRot);
                sync.SetLeftHandOverride(true, lPos, lRot, 1f);
                sync.SetRightHandOverride(selectedWeapon == 2, rPos, rRot, 1f);
            }
            else
            {
                previewWeapon.transform.localPosition = basePos;
                previewWeapon.transform.localRotation = Quaternion.identity;
                sync.SetLeftHandOverride(false, Vector3.zero, Quaternion.identity, 0f);
                sync.SetRightHandOverride(false, Vector3.zero, Quaternion.identity, 0f);
            }
            sync.EvaluateNow();
        }
    }

    void SavePreviewToPrefab()
    {
        if (previewWeapon == null) return;
        Vector3 savedPos = previewWeapon.transform.localPosition;
        Quaternion savedRot = previewWeapon.transform.localRotation;
        Transform scaleT = previewWeapon.transform.Find("Model") ?? previewWeapon.transform;
        Vector3 savedScale = scaleT.localScale;

        if (currentProfile != null)
        {
            if (previewMode == PreviewMode.Ads)
            {
                currentProfile.CaptureHandSockets(previewWeapon.transform, true);
                currentProfile.ApplyHandSockets(previewWeapon.transform, false);
                currentProfile.CaptureFromSockets(previewWeapon.transform);
            }
            else if (previewMode == PreviewMode.Hipfire)
            {
                currentProfile.CaptureFromSockets(previewWeapon.transform);
            }
            currentProfile.ApplyToSockets(previewWeapon.transform);
        }

        previewWeapon.transform.localPosition = Vector3.zero;
        previewWeapon.transform.localRotation = Quaternion.identity;
        scaleT.localScale = Vector3.one;

        string path = WeaponPrefabsDir + "/" + WeaponNames[selectedWeapon] + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(previewWeapon, path);

        previewWeapon.transform.localPosition = savedPos;
        previewWeapon.transform.localRotation = savedRot;
        scaleT.localScale = savedScale;
        if (currentProfile != null && previewMode == PreviewMode.Ads)
            currentProfile.ApplyHandSockets(previewWeapon.transform, true);

        Debug.Log("[WeaponSocketEditor] Sockets salvos no prefab: " + path);
    }

    void SaveViewArmsConfig()
    {
        if (previewArms == null) return;
        ViewmodelIKSync previewSync = previewArms.GetComponent<ViewmodelIKSync>();
        if (previewSync == null) return;
        float curlDeg = previewSync.maxFingerCurlDeg;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ArmsPrefabPath);
        try
        {
            ViewmodelIKSync assetSync = prefabRoot.GetComponent<ViewmodelIKSync>();
            if (assetSync != null && Mathf.Abs(assetSync.maxFingerCurlDeg - curlDeg) > 0.001f)
            {
                assetSync.maxFingerCurlDeg = curlDeg;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ArmsPrefabPath);
                Debug.Log("[WeaponSocketEditor] ViewArms atualizado em: " + ArmsPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    void SavePreviewToProfile()
    {
        if (previewWeapon == null || currentProfile == null) return;
        if (previewMode == PreviewMode.Ads)
        {
            currentProfile.CaptureHandSockets(previewWeapon.transform, true);
            currentProfile.ApplyHandSockets(previewWeapon.transform, false);
            currentProfile.CaptureFromSockets(previewWeapon.transform);
            currentProfile.ApplyHandSockets(previewWeapon.transform, true);
        }
        else
        {
            currentProfile.CaptureFromSockets(previewWeapon.transform);
        }
        EditorUtility.SetDirty(currentProfile);
        AssetDatabase.SaveAssets();
        Debug.Log("[WeaponSocketEditor] Preset salvo no ScriptableObject: " + currentProfile.name);
    }

    void ClearPreview()
    {
        if (previewRoot != null) DestroyImmediate(previewRoot);
        GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name.StartsWith("_ViewmodelPreview_"))
                DestroyImmediate(roots[i]);
        }
        previewRoot = null;
        previewWeapon = null;
        previewArms = null;
        activeHandle = HandleTarget.None;
    }

    void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        SceneView.duringSceneGui -= OnSceneGUI;
        ClearPreview();
    }

    static void EnsureDir(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string folder = Path.GetFileName(path);
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }
    }

    static Transform FindByName(Transform[] list, string targetName)
    {
        for (int i = 0; i < list.Length; i++)
            if (list[i].name == targetName) return list[i];
        return null;
    }

    static Transform FindChildRecursive(Transform root, string targetName)
    {
        foreach (Transform c in root.GetComponentsInChildren<Transform>(true))
            if (c.name == targetName) return c;
        return null;
    }
}
