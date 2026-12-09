using System;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerStatusAndCollision : MonoBehaviour
{
    [Header("玩家數值")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    public float maxStamina = 100f;
    public float currentStamina = 100f;
    public float staminaRegenPerSec = 20f;
    public float staminaRegenDelay = 0.4f;

    [Header("重力與場外掉落出局")]
    public float gravity = 15f;
    public float fallOutY = -5f;
    public float waitingSafeHalfSize = 7.5f;

    [Header("滾石與風場參數")]
    public float rockDamage = 25f;
    public float rockKnockbackSpeed = 6f;
    public float hitInvincibleSeconds = 0.6f;

    public bool IsGameplayRunning { get; set; }
    public bool IsEliminated { get; private set; }
    public bool IsStaminaRegenPaused { get; set; }
    public event Action<string> OnPlayerEliminated;

    private CharacterController _cc;
    private Vector3 _windVelocity;
    private Vector3 _knockbackVelocity;
    private Vector3 _dashVelocity;
    private float _verticalVelocity;
    private float _invincibleTimer;
    private float _staminaRegenDelayTimer;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        currentHealth = maxHealth;
        currentStamina = maxStamina;
    }

    private void Update()
    {
        if (IsEliminated) return;

        if (_invincibleTimer > 0f)
        {
            _invincibleTimer -= Time.deltaTime;
        }

        if (_staminaRegenDelayTimer > 0f)
        {
            _staminaRegenDelayTimer -= Time.deltaTime;
        }
        else if (!IsStaminaRegenPaused && currentStamina < maxStamina)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenPerSec * Time.deltaTime);
        }

        if (_cc.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -2f;
        }
        else
        {
            _verticalVelocity -= gravity * Time.deltaTime;
        }

        Vector3 horizontalVel = IsGameplayRunning
            ? (_windVelocity + _knockbackVelocity + _dashVelocity)
            : Vector3.zero;

        Vector3 totalMotion = new Vector3(horizontalVel.x, _verticalVelocity, horizontalVel.z);
        _cc.Move(totalMotion * Time.deltaTime);

        _dashVelocity = Vector3.zero;
        _windVelocity = Vector3.Lerp(_windVelocity, Vector3.zero, 10f * Time.deltaTime);
        _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, Vector3.zero, 6f * Time.deltaTime);

        if (!IsGameplayRunning)
        {
            ClampInsideSafeArea();
            return;
        }

        if (transform.position.y <= fallOutY)
        {
            Eliminate("FELL OUT!");
        }
    }

    private void ClampInsideSafeArea()
    {
        Vector3 pos = transform.position;
        float cx = Mathf.Clamp(pos.x, -waitingSafeHalfSize, waitingSafeHalfSize);
        float cz = Mathf.Clamp(pos.z, -waitingSafeHalfSize, waitingSafeHalfSize);
        if (!Mathf.Approximately(cx, pos.x) || !Mathf.Approximately(cz, pos.z))
        {
            _cc.Move(new Vector3(cx - pos.x, 0f, cz - pos.z));
        }
    }

    public void ResetPlayer(Vector3 spawnPosition)
    {
        IsEliminated = false;
        IsStaminaRegenPaused = false;
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        _windVelocity = Vector3.zero;
        _knockbackVelocity = Vector3.zero;
        _dashVelocity = Vector3.zero;
        _verticalVelocity = 0f;
        _invincibleTimer = 0f;
        _staminaRegenDelayTimer = 0f;

        _cc.enabled = false;
        transform.position = spawnPosition;
        _cc.enabled = true;
    }

    public void ApplyDashVelocity(Vector3 velocity)
    {
        if (!IsGameplayRunning || IsEliminated) return;
        _dashVelocity = new Vector3(velocity.x, 0f, velocity.z);
    }

    public void ApplyWindForce(Vector3 windDirection, float forceSpeed)
    {
        if (!IsGameplayRunning || IsEliminated) return;
        Vector3 dir = new Vector3(windDirection.x, 0f, windDirection.z).normalized;
        _windVelocity = dir * forceSpeed;
    }

    public void TakeRockHit(Vector3 hitDirection)
    {
        if (!IsGameplayRunning || IsEliminated || _invincibleTimer > 0f) return;

        _invincibleTimer = hitInvincibleSeconds;
        currentHealth = Mathf.Max(0f, currentHealth - rockDamage);
        Vector3 pushDir = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized;
        _knockbackVelocity = pushDir * rockKnockbackSpeed;

        if (currentHealth <= 0f)
        {
            Eliminate("OUT OF HP!");
        }
    }

    public bool TryConsumeStamina(float amount)
    {
        if (!IsGameplayRunning || IsEliminated || currentStamina < amount) return false;
        currentStamina = Mathf.Max(0f, currentStamina - amount);
        _staminaRegenDelayTimer = staminaRegenDelay;
        return true;
    }

    private void Eliminate(string reason)
    {
        if (IsEliminated) return;

        IsEliminated = true;
        IsStaminaRegenPaused = true;
        _windVelocity = Vector3.zero;
        _knockbackVelocity = Vector3.zero;
        _dashVelocity = Vector3.zero;
        _verticalVelocity = 0f;

        Debug.Log($"[Player] {reason}");
        OnPlayerEliminated?.Invoke(reason);
    }
}