using System;
using UnityEngine;

[Serializable]
public struct HandFingerPose
{
    [Range(-1f, 1f)] public float thumbCurl;
    [Range(-1f, 1f)] public float indexCurl;
    [Range(-1f, 1f)] public float middleCurl;
    [Range(-1f, 1f)] public float ringCurl;
    [Range(-1f, 1f)] public float pinkyCurl;
    [Range(-70f, 70f)] public float thumbSpread;
    public Vector3 thumbBaseRot;

    public static HandFingerPose DefaultGrip()
    {
        return new HandFingerPose
        {
            thumbCurl = 0.55f,
            indexCurl = 0.32f,
            middleCurl = 0.85f,
            ringCurl = 0.85f,
            pinkyCurl = 0.85f,
            thumbSpread = 4f,
            thumbBaseRot = Vector3.zero
        };
    }

    public static HandFingerPose DefaultSupport()
    {
        return new HandFingerPose
        {
            thumbCurl = 0.42f,
            indexCurl = 0.68f,
            middleCurl = 0.72f,
            ringCurl = 0.74f,
            pinkyCurl = 0.74f,
            thumbSpread = 5f,
            thumbBaseRot = Vector3.zero
        };
    }

    public static HandFingerPose Lerp(HandFingerPose a, HandFingerPose b, float t)
    {
        return new HandFingerPose
        {
            thumbCurl = Mathf.Lerp(a.thumbCurl, b.thumbCurl, t),
            indexCurl = Mathf.Lerp(a.indexCurl, b.indexCurl, t),
            middleCurl = Mathf.Lerp(a.middleCurl, b.middleCurl, t),
            ringCurl = Mathf.Lerp(a.ringCurl, b.ringCurl, t),
            pinkyCurl = Mathf.Lerp(a.pinkyCurl, b.pinkyCurl, t),
            thumbSpread = Mathf.Lerp(a.thumbSpread, b.thumbSpread, t),
            thumbBaseRot = Vector3.Lerp(a.thumbBaseRot, b.thumbBaseRot, t)
        };
    }
}

/// <summary>
/// Preset de sockets e poses de dedos por arma, salvo como asset para ajuste visual no Editor.
/// </summary>
[CreateAssetMenu(fileName = "WeaponSocketProfile", menuName = "Robot Fatal Shooter/Weapon Socket Profile")]
public class WeaponSocketProfile : ScriptableObject
{
    public string weaponName;

    [Header("Sockets Locais (espaco do Prefab da Arma)")]
    public Vector3 rightHandPos;
    public Vector3 rightHandRot;
    public Vector3 leftHandPos;
    public Vector3 leftHandRot;
    public Vector3 muzzlePos;
    public Vector3 muzzleRot;
    public Vector3 aimPointPos;
    public Vector3 aimPointRot;

    [Header("Offsets de Viewmodel (espaco da Camera)")]
    public Vector3 hipOffset = new Vector3(0.20f, -0.19f, 0.30f);
    public Vector3 adsOffset = new Vector3(0f, -0.125f, 0.135f);
    [Range(0.4f, 2.5f)] public float weaponScale = 1f;

    [Header("Posicao/Alcance dos Bracos - Hipfire (por Arma)")]
    public Vector3 armsOffset = new Vector3(0f, -0.23f, 0.22f);
    public Vector3 armsScale = new Vector3(1.14f, 1.14f, 1.22f);
    public Vector3 rightShoulderOffset = Vector3.zero;
    public Vector3 leftShoulderOffset = Vector3.zero;
    public Vector3 rightElbowHintOffset = new Vector3(0.35f, -0.45f, -0.10f);
    public Vector3 leftElbowHintOffset = new Vector3(-0.36f, -0.45f, -0.08f);
    public Vector3 rightHandRotOffset = new Vector3(90f, 0f, 0f);
    public Vector3 leftHandRotOffset = new Vector3(90f, 0f, 0f);

    [Header("Posicao/Alcance dos Bracos - ADS (por Arma)")]
    public Vector3 adsArmsOffset = Vector3.zero;
    public Vector3 adsArmsScale = new Vector3(1.14f, 1.14f, 1.22f);
    public Vector3 adsRightShoulderOffset = Vector3.zero;
    public Vector3 adsLeftShoulderOffset = Vector3.zero;
    public Vector3 adsRightElbowHintOffset = new Vector3(0.35f, -0.45f, -0.10f);
    public Vector3 adsLeftElbowHintOffset = new Vector3(-0.36f, -0.45f, -0.08f);
    public Vector3 adsRightHandPos;
    public Vector3 adsRightHandRot;
    public Vector3 adsLeftHandPos;
    public Vector3 adsLeftHandRot;
    public Vector3 adsRightHandRotOffset = new Vector3(90f, 0f, 0f);
    public Vector3 adsLeftHandRotOffset = new Vector3(90f, 0f, 0f);
    public HandFingerPose adsRightFingers = HandFingerPose.DefaultGrip();
    public HandFingerPose adsLeftFingers = HandFingerPose.DefaultSupport();
    [HideInInspector] public bool adsArmPoseInitialized;
    [HideInInspector] public bool adsFullPoseInitialized;

    [Header("Poses Basicas dos Dedos")]
    public HandFingerPose rightFingers = HandFingerPose.DefaultGrip();
    public HandFingerPose leftFingers = HandFingerPose.DefaultSupport();

    [Header("Ajustes de Recarga")]
    public Vector3 magGrabPosOffset = Vector3.zero;
    public Vector3 magGrabRotOffset = Vector3.zero;
    public Vector3 boltGrabPosOffset = Vector3.zero;
    public Vector3 boltGrabRotOffset = Vector3.zero;
    public Vector3 reloadWeaponPosOffset = Vector3.zero;
    public Vector3 reloadWeaponRotOffset = Vector3.zero;

    void OnEnable()
    {
        EnsureDefaults();
    }

    void OnValidate()
    {
        EnsureDefaults();
    }

    void EnsureDefaults()
    {
        if (weaponScale <= 0.01f) weaponScale = 1f;
        if (!adsArmPoseInitialized)
        {
            adsArmsOffset = armsOffset + (adsOffset - hipOffset);
            adsRightShoulderOffset = rightShoulderOffset;
            adsLeftShoulderOffset = leftShoulderOffset;
            adsRightElbowHintOffset = rightElbowHintOffset;
            adsLeftElbowHintOffset = leftElbowHintOffset;
            adsArmPoseInitialized = true;
        }
        if (!adsFullPoseInitialized)
        {
            adsArmsScale = armsScale;
            adsRightHandPos = rightHandPos;
            adsRightHandRot = rightHandRot;
            adsLeftHandPos = leftHandPos;
            adsLeftHandRot = leftHandRot;
            adsRightHandRotOffset = rightHandRotOffset;
            adsLeftHandRotOffset = leftHandRotOffset;
            adsRightFingers = rightFingers;
            adsLeftFingers = leftFingers;
            adsFullPoseInitialized = true;
        }
    }

    public void CopyHipfireToAds()
    {
        adsArmsOffset = armsOffset + (adsOffset - hipOffset);
        adsArmsScale = armsScale;
        adsRightShoulderOffset = rightShoulderOffset;
        adsLeftShoulderOffset = leftShoulderOffset;
        adsRightElbowHintOffset = rightElbowHintOffset;
        adsLeftElbowHintOffset = leftElbowHintOffset;
        adsRightHandPos = rightHandPos;
        adsRightHandRot = rightHandRot;
        adsLeftHandPos = leftHandPos;
        adsLeftHandRot = leftHandRot;
        adsRightHandRotOffset = rightHandRotOffset;
        adsLeftHandRotOffset = leftHandRotOffset;
        adsRightFingers = rightFingers;
        adsLeftFingers = leftFingers;
        adsArmPoseInitialized = true;
        adsFullPoseInitialized = true;
    }

    public void ApplyHandSockets(Transform weaponRoot, bool adsMode)
    {
        if (weaponRoot == null) return;
        ApplySocket(weaponRoot, "Socket_RightHand", adsMode ? adsRightHandPos : rightHandPos, adsMode ? adsRightHandRot : rightHandRot);
        ApplySocket(weaponRoot, "Socket_LeftHand", adsMode ? adsLeftHandPos : leftHandPos, adsMode ? adsLeftHandRot : leftHandRot);
    }

    public void CaptureHandSockets(Transform weaponRoot, bool adsMode)
    {
        if (weaponRoot == null) return;
        if (adsMode)
        {
            CaptureSocket(weaponRoot, "Socket_RightHand", ref adsRightHandPos, ref adsRightHandRot);
            CaptureSocket(weaponRoot, "Socket_LeftHand", ref adsLeftHandPos, ref adsLeftHandRot);
        }
        else
        {
            CaptureSocket(weaponRoot, "Socket_RightHand", ref rightHandPos, ref rightHandRot);
            CaptureSocket(weaponRoot, "Socket_LeftHand", ref leftHandPos, ref leftHandRot);
        }
    }

    public void ApplyToSockets(Transform weaponRoot)
    {
        if (weaponRoot == null) return;
        ApplySocket(weaponRoot, "Socket_RightHand", rightHandPos, rightHandRot);
        ApplySocket(weaponRoot, "Socket_LeftHand", leftHandPos, leftHandRot);
        ApplySocket(weaponRoot, "MuzzlePoint", muzzlePos, muzzleRot);
        ApplySocket(weaponRoot, "AimPoint", aimPointPos, aimPointRot);
    }

    public void CaptureFromSockets(Transform weaponRoot)
    {
        if (weaponRoot == null) return;
        CaptureSocket(weaponRoot, "Socket_RightHand", ref rightHandPos, ref rightHandRot);
        CaptureSocket(weaponRoot, "Socket_LeftHand", ref leftHandPos, ref leftHandRot);
        CaptureSocket(weaponRoot, "MuzzlePoint", ref muzzlePos, ref muzzleRot);
        CaptureSocket(weaponRoot, "AimPoint", ref aimPointPos, ref aimPointRot);
    }

    static void ApplySocket(Transform root, string socketName, Vector3 pos, Vector3 rot)
    {
        Transform t = root.Find(socketName);
        if (t == null) return;
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(rot);
    }

    static void CaptureSocket(Transform root, string socketName, ref Vector3 pos, ref Vector3 rot)
    {
        Transform t = root.Find(socketName);
        if (t == null) return;
        pos = t.localPosition;
        rot = t.localEulerAngles;
    }
}
