using System.Collections.Generic;
using UnityEngine;
using XRInput = UnityEngine.XR;
using InputSys = UnityEngine.InputSystem;
using InputSysXR = UnityEngine.InputSystem.XR;

public class VRHeadPoseFix : MonoBehaviour
{
    [Header("追蹤設定")]
    public bool applyRotation = true;
    public bool applyPosition = true;
    public bool disableDefaultTrackedPoseDriver = true;

    [Header("除錯紀錄（轉頭正常後可取消勾選）")]
    public bool logDebug = true;

    private readonly List<XRInput.XRNodeState> _nodeStates = new List<XRInput.XRNodeState>();
    private InputSysXR.TrackedPoseDriver _defaultTpd;
    private float _logTimer;

    private string _lastSource = "None";
    private Quaternion _nodeEyeRot = Quaternion.identity;
    private Quaternion _devRot = Quaternion.identity;
    private Quaternion _hmdCenterRot = Quaternion.identity;
    private Quaternion _hmdDevRot = Quaternion.identity;
    private bool _hasNodeEyeRot;
    private bool _hasDevRot;
    private bool _hasHmd;

    private void Awake()
    {
        _defaultTpd = GetComponent<InputSysXR.TrackedPoseDriver>();
        if (disableDefaultTrackedPoseDriver && _defaultTpd != null)
        {
            _defaultTpd.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (disableDefaultTrackedPoseDriver && _defaultTpd != null)
        {
            _defaultTpd.enabled = false;
        }
        Application.onBeforeRender += OnBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
    }

    private void Update()
    {
        ApplyHeadPose();

        if (logDebug)
        {
            _logTimer += Time.unscaledDeltaTime;
            if (_logTimer >= 1f)
            {
                _logTimer = 0f;
                Debug.Log(
                    $"[HeadTrack] Source={_lastSource} | " +
                    $"NodeEye={(_hasNodeEyeRot ? _nodeEyeRot.eulerAngles.ToString("F1") : "N/A")} | " +
                    $"XRDev={(_hasDevRot ? _devRot.eulerAngles.ToString("F1") : "N/A")} | " +
                    $"HMD_Center={(_hasHmd ? _hmdCenterRot.eulerAngles.ToString("F1") : "N/A")} | " +
                    $"HMD_Dev={(_hasHmd ? _hmdDevRot.eulerAngles.ToString("F1") : "N/A")} | " +
                    $"CamLocal={transform.localEulerAngles:F1}"
                );
            }
        }
    }

    private void OnBeforeRender()
    {
        ApplyHeadPose();
    }

    private void ApplyHeadPose()
    {
        bool gotRot = false;
        bool gotPos = false;
        Quaternion bestRot = Quaternion.identity;
        Vector3 bestPos = Vector3.zero;
        string source = "None";

        // 1. 直接從原生 OpenXR InputTracking 讀取 CenterEye / Head
        _hasNodeEyeRot = false;
        _nodeStates.Clear();
        XRInput.InputTracking.GetNodeStates(_nodeStates);
        for (int i = 0; i < _nodeStates.Count; i++)
        {
            var ns = _nodeStates[i];
            if (ns.nodeType == XRInput.XRNode.CenterEye || ns.nodeType == XRInput.XRNode.Head)
            {
                if (ns.TryGetRotation(out Quaternion r) && IsValidQuat(r))
                {
                    if (!_hasNodeEyeRot || ns.nodeType == XRInput.XRNode.CenterEye)
                    {
                        _nodeEyeRot = r;
                        _hasNodeEyeRot = true;
                    }
                    if (!gotRot || (!IsNearlyIdentity(r) && IsNearlyIdentity(bestRot)))
                    {
                        bestRot = r;
                        gotRot = true;
                        source = "XRNode." + ns.nodeType;
                    }
                }
                if (ns.TryGetPosition(out Vector3 p))
                {
                    if (!gotPos || ns.nodeType == XRInput.XRNode.CenterEye)
                    {
                        bestPos = p;
                        gotPos = true;
                    }
                }
            }
        }

        // 2. 從原生 XR InputDevices 讀取
        _hasDevRot = false;
        XRInput.InputDevice hmdDev = XRInput.InputDevices.GetDeviceAtXRNode(XRInput.XRNode.CenterEye);
        if (!hmdDev.isValid)
        {
            hmdDev = XRInput.InputDevices.GetDeviceAtXRNode(XRInput.XRNode.Head);
        }
        if (hmdDev.isValid)
        {
            if (hmdDev.TryGetFeatureValue(XRInput.CommonUsages.centerEyeRotation, out Quaternion cr) && IsValidQuat(cr))
            {
                _devRot = cr;
                _hasDevRot = true;
            }
            else if (hmdDev.TryGetFeatureValue(XRInput.CommonUsages.deviceRotation, out Quaternion dr) && IsValidQuat(dr))
            {
                _devRot = dr;
                _hasDevRot = true;
            }

            if (_hasDevRot && (!gotRot || (!IsNearlyIdentity(_devRot) && IsNearlyIdentity(bestRot))))
            {
                bestRot = _devRot;
                gotRot = true;
                source = "XRInputDevice";
            }

            if (!gotPos)
            {
                if (hmdDev.TryGetFeatureValue(XRInput.CommonUsages.centerEyePosition, out Vector3 cp))
                {
                    bestPos = cp;
                    gotPos = true;
                }
                else if (hmdDev.TryGetFeatureValue(XRInput.CommonUsages.devicePosition, out Vector3 dp))
                {
                    bestPos = dp;
                    gotPos = true;
                }
            }
        }

        // 3. 從 Input System XRHMD 備援讀取
        var hmd = InputSys.InputSystem.GetDevice<InputSysXR.XRHMD>();
        _hasHmd = hmd != null;
        if (hmd != null)
        {
            if (hmd.centerEyeRotation != null)
            {
                _hmdCenterRot = hmd.centerEyeRotation.ReadValue();
                if (IsValidQuat(_hmdCenterRot) && (!gotRot || (!IsNearlyIdentity(_hmdCenterRot) && IsNearlyIdentity(bestRot))))
                {
                    bestRot = _hmdCenterRot;
                    gotRot = true;
                    source = "XRHMD.centerEyeRotation";
                }
            }
            if (hmd.deviceRotation != null)
            {
                _hmdDevRot = hmd.deviceRotation.ReadValue();
                if (IsValidQuat(_hmdDevRot) && (!gotRot || (!IsNearlyIdentity(_hmdDevRot) && IsNearlyIdentity(bestRot))))
                {
                    bestRot = _hmdDevRot;
                    gotRot = true;
                    source = "XRHMD.deviceRotation";
                }
            }
            if (!gotPos && hmd.centerEyePosition != null)
            {
                bestPos = hmd.centerEyePosition.ReadValue();
                gotPos = true;
            }
        }

        _lastSource = source;

        if (applyRotation && gotRot)
        {
            transform.localRotation = bestRot;
        }
        if (applyPosition && gotPos)
        {
            transform.localPosition = bestPos;
        }
    }

    private static bool IsValidQuat(Quaternion q)
    {
        float sqr = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        return sqr > 0.0001f;
    }

    private static bool IsNearlyIdentity(Quaternion q)
    {
        return Quaternion.Angle(q, Quaternion.identity) < 0.05f;
    }
}