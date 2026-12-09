using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

[RequireComponent(typeof(PlayerStatusAndCollision))]
public class VRSprintAndDash : MonoBehaviour
{
    [Header("元件參考（留空會自動尋找）")]
    public ContinuousMoveProvider moveProvider;
    public Transform headCamera;

    [Header("左手食指板機：加速衝刺 (Sprint)")]
    public float normalMoveSpeed = 4.5f;
    public float sprintMoveSpeed = 8.0f;
    public float triggerThreshold = 0.5f;
    public float sprintStaminaPerSec = 30f;
    public float minStaminaToStartSprint = 10f;
    public bool drainStaminaOnlyWhenMoving = true;

    [Header("右手 Primary Button：往前瞬間滑步 (Dash)")]
    public float dashDistance = 3.5f;
    public float dashDuration = 0.16f;
    public float dashStaminaCost = 35f;
    public float dashCooldown = 0.8f;

    [Header("除錯與相容設定")]
    public bool disableDefaultXriJump = true;
    public bool disableGrabMoveAndTeleport = true;
    public bool enableKeyboardTest = true;

    private PlayerStatusAndCollision _playerStatus;
    private GameObject _moveObj;
    private InputAction _leftTriggerAction;
    private InputAction _leftStickAction;
    private InputAction _rightPrimaryAction;

    private bool _isSprinting;
    private bool _isDashing;
    private float _dashTimer;
    private float _dashCooldownTimer;
    private Vector3 _dashDirection;

    private void Awake()
    {
        _playerStatus = GetComponent<PlayerStatusAndCollision>();

        if (moveProvider == null)
        {
            moveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
        }
        if (moveProvider != null)
        {
            _moveObj = moveProvider.gameObject;
        }

        if (headCamera == null)
        {
            Camera cam = GetComponentInChildren<Camera>(true);
            headCamera = cam != null ? cam.transform : (Camera.main != null ? Camera.main.transform : transform);
        }

        if (disableDefaultXriJump)
        {
            SetChildActive("Locomotion/Jump", false);
        }
        if (disableGrabMoveAndTeleport)
        {
            SetChildActive("Locomotion/Grab Move", false);
            SetChildActive("Locomotion/Teleportation", false);
            SetChildActive("Locomotion/Climb", false);
            SetChildActive("Locomotion/Climb Teleport", false);
        }

        _leftTriggerAction = new InputAction("LeftSprintTrigger", InputActionType.Value);
        _leftTriggerAction.AddBinding("<XRController>{LeftHand}/{Trigger}");
        _leftTriggerAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        if (enableKeyboardTest)
        {
            _leftTriggerAction.AddBinding("<Keyboard>/leftShift");
        }

        _leftStickAction = new InputAction("LeftMoveStick", InputActionType.Value);
        _leftStickAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");

        _rightPrimaryAction = new InputAction("RightDashButton", InputActionType.Button);
        _rightPrimaryAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        if (enableKeyboardTest)
        {
            _rightPrimaryAction.AddBinding("<Keyboard>/space");
        }
    }

    private void SetChildActive(string path, bool active)
    {
        Transform child = transform.Find(path);
        if (child != null)
        {
            child.gameObject.SetActive(active);
        }
    }

    private void OnEnable()
    {
        _leftTriggerAction?.Enable();
        _leftStickAction?.Enable();
        _rightPrimaryAction?.Enable();
    }

    private void OnDisable()
    {
        _leftTriggerAction?.Disable();
        _leftStickAction?.Disable();
        _rightPrimaryAction?.Disable();

        if (moveProvider != null)
        {
            moveProvider.moveSpeed = normalMoveSpeed;
        }
        if (_playerStatus != null)
        {
            _playerStatus.IsStaminaRegenPaused = false;
        }
    }

    private void Update()
    {
        if (_playerStatus == null) return;

        bool canMove = _playerStatus.IsGameplayRunning && !_playerStatus.IsEliminated;

        if (_moveObj != null && _moveObj.activeSelf != canMove)
        {
            _moveObj.SetActive(canMove);
        }
        if (moveProvider != null && moveProvider.enabled != canMove)
        {
            moveProvider.enabled = canMove;
        }

        if (!canMove)
        {
            _isSprinting = false;
            _isDashing = false;
            _dashTimer = 0f;
            _dashCooldownTimer = 0f;
            _playerStatus.IsStaminaRegenPaused = _playerStatus.IsEliminated;
            if (moveProvider != null)
            {
                moveProvider.moveSpeed = 0f;
            }
            return;
        }

        if (_dashCooldownTimer > 0f)
        {
            _dashCooldownTimer -= Time.deltaTime;
        }

        HandleSprint();
        HandleDash();
    }

    private void HandleSprint()
    {
        bool triggerHeld = _leftTriggerAction.ReadValue<float>() >= triggerThreshold;
        bool isMoving = !drainStaminaOnlyWhenMoving || IsMoveInputActive();

        bool canSprint = triggerHeld && isMoving && !_isDashing;
        if (canSprint)
        {
            if (!_isSprinting && _playerStatus.currentStamina < minStaminaToStartSprint)
            {
                canSprint = false;
            }
            else if (!_playerStatus.TryConsumeStamina(sprintStaminaPerSec * Time.deltaTime))
            {
                canSprint = false;
            }
        }

        _isSprinting = canSprint;
        _playerStatus.IsStaminaRegenPaused = _isSprinting || _isDashing;

        if (moveProvider != null)
        {
            moveProvider.moveSpeed = _isSprinting ? sprintMoveSpeed : normalMoveSpeed;
        }
    }

    private void HandleDash()
    {
        if (!_isDashing && _dashCooldownTimer <= 0f && _rightPrimaryAction.WasPressedThisFrame())
        {
            if (_playerStatus.TryConsumeStamina(dashStaminaCost))
            {
                _dashDirection = GetHeadHorizontalForward();
                _isDashing = true;
                _dashTimer = Mathf.Max(0.05f, dashDuration);
                _dashCooldownTimer = dashCooldown;

                GameAudioManager.Instance?.PlayDash(); // 播放玩家 1 滑步音效
            }
        }

        if (_isDashing)
        {
            float dashSpeed = dashDistance / Mathf.Max(0.05f, dashDuration);
            _playerStatus.ApplyDashVelocity(_dashDirection * dashSpeed);

            _dashTimer -= Time.deltaTime;
            if (_dashTimer <= 0f)
            {
                _isDashing = false;
            }
        }
    }

    private bool IsMoveInputActive()
    {
        if (_leftStickAction.ReadValue<Vector2>().sqrMagnitude > 0.04f)
        {
            return true;
        }

        if (enableKeyboardTest && Keyboard.current != null)
        {
            return Keyboard.current.wKey.isPressed ||
                   Keyboard.current.aKey.isPressed ||
                   Keyboard.current.sKey.isPressed ||
                   Keyboard.current.dKey.isPressed;
        }

        return false;
    }

    private Vector3 GetHeadHorizontalForward()
    {
        Vector3 fwd = headCamera != null ? headCamera.forward : transform.forward;
        fwd.y = 0f;
        return fwd.sqrMagnitude > 0.001f ? fwd.normalized : transform.forward;
    }

    private void OnDestroy()
    {
        _leftTriggerAction?.Dispose();
        _leftStickAction?.Dispose();
        _rightPrimaryAction?.Dispose();
    }
}