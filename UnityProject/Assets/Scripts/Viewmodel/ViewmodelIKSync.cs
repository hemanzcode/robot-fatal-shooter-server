using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// Sincroniza em LateUpdate os alvos de TwoBoneIKConstraint das maos com os Sockets da arma ativa,
/// aplica hints de cotovelo no espaco da camera e aplica poses de dedos sem alocacoes por quadro.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(50)]
public class ViewmodelIKSync : MonoBehaviour
{
    public const string SocketRightName = "Socket_RightHand";
    public const string SocketLeftName = "Socket_LeftHand";
    public const string MuzzlePointName = "MuzzlePoint";
    public const string AimPointName = "AimPoint";

    [Header("Animation Rigging")]
    public RigBuilder rigBuilder;
    public TwoBoneIKConstraint rightArmIK;
    public TwoBoneIKConstraint leftArmIK;
    public Transform rightHandTarget;
    public Transform rightElbowHint;
    public Transform leftHandTarget;
    public Transform leftElbowHint;

    [Header("Hints de Cotovelo (espaco da Camera)")]
    public Vector3 rightElbowHintCamOffset = new Vector3(0.35f, -0.45f, -0.10f);
    public Vector3 leftElbowHintCamOffset = new Vector3(-0.36f, -0.45f, -0.08f);

    [Header("Compensacao de Eixo dos Ossos (Blender -> Unity)")]
    public Vector3 rightHandRotOffset = new Vector3(90f, 0f, 0f);
    public Vector3 leftHandRotOffset = new Vector3(90f, 0f, 0f);

    [Header("Configuracao dos Dedos")]
    public Vector3 fingerCurlAxis = new Vector3(0f, 0f, 1f);
    public float maxFingerCurlDeg = 65f;

    Transform camRef;
    Transform activeWeapon;
    Transform socketRight;
    Transform socketLeft;
    WeaponSocketProfile activeProfile;

    bool overrideRightActive;
    Vector3 overrideRightLocalPos;
    Quaternion overrideRightLocalRot = Quaternion.identity;
    float overrideRightWeight;

    bool overrideLeftActive;
    Vector3 overrideLeftLocalPos;
    Quaternion overrideLeftLocalRot = Quaternion.identity;
    float overrideLeftWeight;

    // 15 ossos por mao: thumb(0..2), point(3..5), middle(6..8), ring(9..11), pink(12..14)
    readonly Transform[] rightFingerBones = new Transform[15];
    readonly Transform[] leftFingerBones = new Transform[15];
    readonly Quaternion[] rightFingerBaseRot = new Quaternion[15];
    readonly Quaternion[] leftFingerBaseRot = new Quaternion[15];
    readonly Vector3[] rightThumbCurlAxes = new Vector3[3];
    readonly Vector3[] leftThumbCurlAxes = new Vector3[3];
    Vector3 rightThumbSpreadAxis = Vector3.up;
    Vector3 leftThumbSpreadAxis = Vector3.up;
    bool bonesCached;
    Vector3 rightShoulderBaseLocalPos;
    Vector3 leftShoulderBaseLocalPos;
    Vector3 lastAppliedRightShoulderOffset;
    Vector3 lastAppliedLeftShoulderOffset;
    bool shouldersCached;
    Animator cachedAnimator;
    bool rigBuiltInEditor;
    float adsBlend;

    static readonly string[] FingerPrefixes = { "thumb", "point", "middle", "ring", "pink" };

    void OnEnable()
    {
        rigBuiltInEditor = false;
    }

    void OnDisable()
    {
        if (!bonesCached) return;
        for (int i = 0; i < 15; i++)
        {
            if (rightFingerBones[i] != null) rightFingerBones[i].localRotation = rightFingerBaseRot[i];
            if (leftFingerBones[i] != null) leftFingerBones[i].localRotation = leftFingerBaseRot[i];
        }
        bonesCached = false;
    }

    void Awake()
    {
        CacheFingerBones();
        EnsureMobileRendererSettings();
    }

    public void EnsureMobileRendererSettings()
    {
        SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            smrs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smrs[i].receiveShadows = false;
            smrs[i].updateWhenOffscreen = true;
            smrs[i].quality = SkinQuality.Auto;
        }
    }

    public void CacheFingerBones()
    {
        if (!shouldersCached)
        {
            if (rightArmIK != null && rightArmIK.data.root != null) rightShoulderBaseLocalPos = rightArmIK.data.root.localPosition;
            if (leftArmIK != null && leftArmIK.data.root != null) leftShoulderBaseLocalPos = leftArmIK.data.root.localPosition;
            shouldersCached = true;
        }
        if (bonesCached) return;
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int f = 0; f < 5; f++)
        {
            for (int j = 0; j < 3; j++)
            {
                int idx = f * 3 + j;
                string rName = FingerPrefixes[f] + (j + 1) + ".R";
                string lName = FingerPrefixes[f] + (j + 1) + ".L";
                Transform rBone = FindByName(all, rName);
                Transform lBone = FindByName(all, lName);
                rightFingerBones[idx] = rBone;
                leftFingerBones[idx] = lBone;
                rightFingerBaseRot[idx] = rBone != null ? rBone.localRotation : Quaternion.identity;
                leftFingerBaseRot[idx] = lBone != null ? lBone.localRotation : Quaternion.identity;
            }
        }
        Vector3 baseAxis = fingerCurlAxis.sqrMagnitude > 0.001f ? fingerCurlAxis.normalized : Vector3.forward;
        CacheThumbAxes(rightFingerBones, baseAxis, rightThumbCurlAxes, ref rightThumbSpreadAxis);
        CacheThumbAxes(leftFingerBones, -baseAxis, leftThumbCurlAxes, ref leftThumbSpreadAxis);
        bonesCached = true;
    }

    static void CacheThumbAxes(Transform[] bones, Vector3 fingerAxis, Vector3[] outCurlAxes, ref Vector3 outSpreadAxis)
    {
        for (int j = 0; j < 3; j++) outCurlAxes[j] = fingerAxis;
        outSpreadAxis = Vector3.up;

        Transform t1 = bones[0], t2 = bones[1], t3 = bones[2];
        Transform i1 = bones[3], i2 = bones[4];
        Transform m1 = bones[6];
        if (t1 == null || t2 == null || i1 == null || i2 == null) return;

        Vector3 indexDirWorld = (i2.position - i1.position).normalized;
        Vector3 indexCurlWorldAxis = i1.TransformDirection(fingerAxis).normalized;
        Vector3 palmInwardWorld = Vector3.Cross(indexCurlWorldAxis, indexDirWorld);
        if (palmInwardWorld.sqrMagnitude < 0.0001f) return;
        palmInwardWorld.Normalize();

        // Direcao de oposicao natural do polegar: em direcao ao dedo medio/indicador + leve inclinacao para a palma
        Vector3 acrossPalm = m1 != null ? (m1.position - t1.position).normalized : (i1.position - t1.position).normalized;
        Vector3 oppDir = (acrossPalm + palmInwardWorld * 0.35f).normalized;

        for (int j = 0; j < 3; j++)
        {
            Transform b = bones[j];
            if (b == null) continue;
            Vector3 segDir = j < 2 && bones[j + 1] != null
                ? (bones[j + 1].position - b.position)
                : (t3 != null ? t3.position - t2.position : t2.position - t1.position);
            if (segDir.sqrMagnitude < 0.000001f) continue;
            Vector3 curlWorld = Vector3.Cross(segDir.normalized, j == 0 ? oppDir : (oppDir + palmInwardWorld * 0.5f).normalized);
            if (curlWorld.sqrMagnitude > 0.0001f)
                outCurlAxes[j] = b.InverseTransformDirection(curlWorld.normalized).normalized;
        }

        Vector3 thumbDir = (t2.position - t1.position).normalized;
        Vector3 spreadMove = Vector3.Cross(palmInwardWorld, thumbDir);
        Vector3 toIndex = i1.position - t1.position;
        float sign = Vector3.Dot(spreadMove, toIndex) > 0f ? -1f : 1f;
        outSpreadAxis = t1.InverseTransformDirection(palmInwardWorld * sign).normalized;
    }

    static Transform FindByName(Transform[] list, string targetName)
    {
        for (int i = 0; i < list.Length; i++)
            if (list[i].name == targetName) return list[i];
        return null;
    }

    public Vector3 RightShoulderBaseLocalPos { get { if (!shouldersCached) CacheFingerBones(); return rightShoulderBaseLocalPos; } }
    public Vector3 LeftShoulderBaseLocalPos { get { if (!shouldersCached) CacheFingerBones(); return leftShoulderBaseLocalPos; } }

    public void SetCameraSpaceReference(Transform camTransform)
    {
        camRef = camTransform;
    }

    public void SetAdsBlend(float t)
    {
        adsBlend = Mathf.Clamp01(t);
    }

    public void SetActiveWeapon(Transform weaponRoot, WeaponSocketProfile profile)
    {
        activeWeapon = weaponRoot;
        activeProfile = profile;
        if (weaponRoot != null)
        {
            Transform[] all = weaponRoot.GetComponentsInChildren<Transform>(true);
            socketRight = FindByName(all, SocketRightName);
            socketLeft = FindByName(all, SocketLeftName);
        }
        else
        {
            socketRight = null;
            socketLeft = null;
        }
    }

    public void SetRightHandOverride(bool active, Vector3 weaponLocalPos, Quaternion weaponLocalRot, float weight = 1f)
    {
        overrideRightActive = active;
        overrideRightLocalPos = weaponLocalPos;
        overrideRightLocalRot = weaponLocalRot;
        overrideRightWeight = Mathf.Clamp01(weight);
    }

    public void SetLeftHandOverride(bool active, Vector3 weaponLocalPos, Quaternion weaponLocalRot, float weight = 1f)
    {
        overrideLeftActive = active;
        overrideLeftLocalPos = weaponLocalPos;
        overrideLeftLocalRot = weaponLocalRot;
        overrideLeftWeight = Mathf.Clamp01(weight);
    }

    void LateUpdate()
    {
        EvaluateNow();
    }

    public void EvaluateNow()
    {
        if (activeWeapon == null) return;
        if (!shouldersCached) CacheFingerBones();

        Vector3 rRotOff = activeProfile != null ? Vector3.Lerp(activeProfile.rightHandRotOffset, activeProfile.adsRightHandRotOffset, adsBlend) : rightHandRotOffset;
        Vector3 lRotOff = activeProfile != null ? Vector3.Lerp(activeProfile.leftHandRotOffset, activeProfile.adsLeftHandRotOffset, adsBlend) : leftHandRotOffset;
        Vector3 rHintOff = activeProfile != null ? Vector3.Lerp(activeProfile.rightElbowHintOffset, activeProfile.adsRightElbowHintOffset, adsBlend) : rightElbowHintCamOffset;
        Vector3 lHintOff = activeProfile != null ? Vector3.Lerp(activeProfile.leftElbowHintOffset, activeProfile.adsLeftElbowHintOffset, adsBlend) : leftElbowHintCamOffset;

        if (activeProfile != null)
        {
            Vector3 curArmsOffset = Vector3.Lerp(activeProfile.armsOffset, activeProfile.adsArmsOffset, adsBlend);
            Vector3 curArmsScale = Vector3.Lerp(activeProfile.armsScale, activeProfile.adsArmsScale, adsBlend);
            Vector3 curRightShoulder = Vector3.Lerp(activeProfile.rightShoulderOffset, activeProfile.adsRightShoulderOffset, adsBlend);
            Vector3 curLeftShoulder = Vector3.Lerp(activeProfile.leftShoulderOffset, activeProfile.adsLeftShoulderOffset, adsBlend);

            transform.localPosition = curArmsOffset;
            transform.localScale = curArmsScale;
            bool shoulderChanged = (curRightShoulder - lastAppliedRightShoulderOffset).sqrMagnitude > 0.000001f ||
                                   (curLeftShoulder - lastAppliedLeftShoulderOffset).sqrMagnitude > 0.000001f;
            if (shoulderChanged)
            {
                ApplyShoulderCameraOffset(rightArmIK != null ? rightArmIK.data.root : null, rightShoulderBaseLocalPos, curRightShoulder);
                ApplyShoulderCameraOffset(leftArmIK != null ? leftArmIK.data.root : null, leftShoulderBaseLocalPos, curLeftShoulder);
                lastAppliedRightShoulderOffset = curRightShoulder;
                lastAppliedLeftShoulderOffset = curLeftShoulder;
                rigBuiltInEditor = false;
                if (Application.isPlaying && rigBuilder != null) rigBuilder.Build();
            }
        }

        if (activeProfile != null)
        {
            SyncHandTargetProfile(rightHandTarget, socketRight, activeProfile.rightHandPos, activeProfile.rightHandRot, activeProfile.rightHandRotOffset, activeProfile.adsRightHandPos, activeProfile.adsRightHandRot, activeProfile.adsRightHandRotOffset, rRotOff, overrideRightActive, overrideRightLocalPos, overrideRightLocalRot, overrideRightWeight);
            SyncHandTargetProfile(leftHandTarget, socketLeft, activeProfile.leftHandPos, activeProfile.leftHandRot, activeProfile.leftHandRotOffset, activeProfile.adsLeftHandPos, activeProfile.adsLeftHandRot, activeProfile.adsLeftHandRotOffset, lRotOff, overrideLeftActive, overrideLeftLocalPos, overrideLeftLocalRot, overrideLeftWeight);
        }
        else
        {
            SyncHandTarget(rightHandTarget, socketRight, rRotOff, overrideRightActive, overrideRightLocalPos, overrideRightLocalRot, overrideRightWeight);
            SyncHandTarget(leftHandTarget, socketLeft, lRotOff, overrideLeftActive, overrideLeftLocalPos, overrideLeftLocalRot, overrideLeftWeight);
        }

        if (camRef != null)
        {
            if (rightElbowHint != null) rightElbowHint.position = camRef.TransformPoint(rHintOff);
            if (leftElbowHint != null) leftElbowHint.position = camRef.TransformPoint(lHintOff);
        }

        if (rightArmIK != null) rightArmIK.data.hintWeight = 1f;
        if (leftArmIK != null) leftArmIK.data.hintWeight = 1f;

        if (activeProfile != null)
        {
            if (!bonesCached) CacheFingerBones();
            HandFingerPose rFingers = HandFingerPose.Lerp(activeProfile.rightFingers, activeProfile.adsRightFingers, adsBlend);
            HandFingerPose lFingers = HandFingerPose.Lerp(activeProfile.leftFingers, activeProfile.adsLeftFingers, adsBlend);
            ApplyFingerPose(rightFingerBones, rightFingerBaseRot, rFingers, true);
            ApplyFingerPose(leftFingerBones, leftFingerBaseRot, lFingers, false);
        }

        if (!Application.isPlaying && rigBuilder != null)
        {
            if (!rigBuiltInEditor)
            {
                rigBuilder.Build();
                rigBuiltInEditor = true;
            }
            rigBuilder.Evaluate(0f);
        }
    }

    void ApplyShoulderCameraOffset(Transform shoulderBone, Vector3 baseLocalPos, Vector3 camSpaceOffset)
    {
        if (shoulderBone == null) return;
        Vector3 worldDelta = camRef != null ? camRef.TransformVector(camSpaceOffset) : transform.TransformVector(camSpaceOffset);
        Transform parent = shoulderBone.parent;
        Vector3 localDelta = parent != null ? parent.InverseTransformVector(worldDelta) : worldDelta;
        shoulderBone.localPosition = baseLocalPos + localDelta;
    }

    void SyncHandTargetProfile(Transform target, Transform socket, Vector3 hipLocalPos, Vector3 hipLocalRot, Vector3 hipRotOffsetEuler, Vector3 adsLocalPos, Vector3 adsLocalRot, Vector3 adsRotOffsetEuler, Vector3 blendedRotOffsetEuler, bool hasOverride, Vector3 ovPos, Quaternion ovRot, float ovWeight)
    {
        if (target == null) return;

        Vector3 hipPos = socket != null && adsBlend <= 0.001f ? socket.position : activeWeapon.TransformPoint(hipLocalPos);
        Quaternion hipRot = (socket != null && adsBlend <= 0.001f ? socket.rotation : activeWeapon.rotation * Quaternion.Euler(hipLocalRot)) * Quaternion.Euler(hipRotOffsetEuler);

        Vector3 basePos = hipPos;
        Quaternion baseRot = hipRot;
        if (adsBlend > 0.001f)
        {
            Vector3 adsPos = activeWeapon.TransformPoint(adsLocalPos);
            Quaternion adsRot = activeWeapon.rotation * Quaternion.Euler(adsLocalRot) * Quaternion.Euler(adsRotOffsetEuler);
            basePos = Vector3.Lerp(hipPos, adsPos, adsBlend);
            baseRot = Quaternion.Slerp(hipRot, adsRot, adsBlend);
        }

        if (hasOverride && ovWeight > 0.001f)
        {
            Vector3 worldOvPos = activeWeapon.TransformPoint(ovPos);
            Quaternion worldOvRot = activeWeapon.rotation * ovRot * Quaternion.Euler(blendedRotOffsetEuler);
            target.position = Vector3.Lerp(basePos, worldOvPos, ovWeight);
            target.rotation = Quaternion.Slerp(baseRot, worldOvRot, ovWeight);
        }
        else
        {
            target.position = basePos;
            target.rotation = baseRot;
        }
    }

    void SyncHandTarget(Transform target, Transform socket, Vector3 rotOffsetEuler, bool hasOverride, Vector3 ovPos, Quaternion ovRot, float ovWeight)
    {
        if (target == null) return;

        Quaternion rotOff = Quaternion.Euler(rotOffsetEuler);
        Vector3 basePos = socket != null ? socket.position : activeWeapon.position;
        Quaternion baseRot = (socket != null ? socket.rotation : activeWeapon.rotation) * rotOff;

        if (hasOverride && ovWeight > 0.001f)
        {
            Vector3 worldOvPos = activeWeapon.TransformPoint(ovPos);
            Quaternion worldOvRot = activeWeapon.rotation * ovRot * rotOff;
            target.position = Vector3.Lerp(basePos, worldOvPos, ovWeight);
            target.rotation = Quaternion.Slerp(baseRot, worldOvRot, ovWeight);
        }
        else
        {
            target.position = basePos;
            target.rotation = baseRot;
        }
    }

    static readonly float[] ThumbJointWeights = { 0.35f, 0.85f, 1.0f };

    void ApplyFingerPose(Transform[] bones, Quaternion[] baseRots, HandFingerPose pose, bool isRight)
    {
        Vector3 baseAxis = fingerCurlAxis.sqrMagnitude > 0.001f ? fingerCurlAxis.normalized : Vector3.forward;
        Vector3 fingerAxis = isRight ? baseAxis : -baseAxis;
        Vector3[] thumbAxes = isRight ? rightThumbCurlAxes : leftThumbCurlAxes;
        Vector3 spreadAxis = isRight ? rightThumbSpreadAxis : leftThumbSpreadAxis;

        ApplyThumb(bones, baseRots, pose.thumbCurl, pose.thumbSpread, pose.thumbBaseRot, thumbAxes, spreadAxis);
        ApplySingleFinger(bones, baseRots, 3, pose.indexCurl, fingerAxis);
        ApplySingleFinger(bones, baseRots, 6, pose.middleCurl, fingerAxis);
        ApplySingleFinger(bones, baseRots, 9, pose.ringCurl, fingerAxis);
        ApplySingleFinger(bones, baseRots, 12, pose.pinkyCurl, fingerAxis);
    }

    void ApplyThumb(Transform[] bones, Quaternion[] baseRots, float curl, float spread, Vector3 baseRotEuler, Vector3[] curlAxes, Vector3 spreadAxis)
    {
        float clamped = Mathf.Clamp(curl, -1f, 1f);
        for (int j = 0; j < 3; j++)
        {
            Transform b = bones[j];
            if (b == null) continue;
            float deg = clamped * maxFingerCurlDeg * ThumbJointWeights[j];
            Quaternion q = baseRots[j];
            if (j == 0)
            {
                if (baseRotEuler.sqrMagnitude > 0.001f) q = q * Quaternion.Euler(baseRotEuler);
                if (Mathf.Abs(spread) > 0.01f) q = q * Quaternion.AngleAxis(spread, spreadAxis);
            }
            q = q * Quaternion.AngleAxis(deg, curlAxes[j]);
            b.localRotation = q;
        }
    }

    void ApplySingleFinger(Transform[] bones, Quaternion[] baseRots, int startIdx, float curl, Vector3 axis)
    {
        float clamped = Mathf.Clamp(curl, -1f, 1f);
        float deg = clamped * maxFingerCurlDeg;
        Quaternion curlQ = Quaternion.AngleAxis(deg, axis);
        for (int j = 0; j < 3; j++)
        {
            int idx = startIdx + j;
            Transform b = bones[idx];
            if (b == null) continue;
            b.localRotation = baseRots[idx] * curlQ;
        }
    }
}
