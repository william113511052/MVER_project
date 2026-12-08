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

    [Header("重力與場外掉落出局")]
    public float gravity = 15f;
    public float fallOutY = -5f; // 掉到此高度即出局並停止墜落（減少 VR 暈眩）

    [Header("滾石與風場參數")]
    public float rockDamage = 25f;
    public float rockKnockbackSpeed = 6f;
    public float hitInvincibleSeconds = 0.6f;

    public bool IsEliminated { get; private set; }
    public event Action<string> OnPlayerEliminated;

    private CharacterController _cc;
    private Vector3 _windVelocity;
    private Vector3 _knockbackVelocity;
    private float _verticalVelocity;
    private float _invincibleTimer;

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

        if (currentStamina < maxStamina)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenPerSec * Time.deltaTime);
        }

        // 重力與貼地偵測：離開地板 Collider 後自動下墜
        if (_cc.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -2f;
        }
        else
        {
            _verticalVelocity -= gravity * Time.deltaTime;
        }

        // 合併風場推力、滾石擊退與重力，單次 Move 確保碰撞穩定
        Vector3 horizontalVel = _windVelocity + _knockbackVelocity;
        Vector3 totalMotion = new Vector3(horizontalVel.x, _verticalVelocity, horizontalVel.z);
        _cc.Move(totalMotion * Time.deltaTime);

        _windVelocity = Vector3.Lerp(_windVelocity, Vector3.zero, 10f * Time.deltaTime);
        _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, Vector3.zero, 6f * Time.deltaTime);

        // 判定掉落出局
        if (transform.position.y <= fallOutY)
        {
            Eliminate("掉落場外！玩家 1 出局！");
        }
    }

    public void ApplyWindForce(Vector3 windDirection, float forceSpeed)
    {
        if (IsEliminated) return;
        Vector3 dir = new Vector3(windDirection.x, 0f, windDirection.z).normalized;
        _windVelocity = dir * forceSpeed;
    }

    public void TakeRockHit(Vector3 hitDirection)
    {
        if (IsEliminated || _invincibleTimer > 0f) return;

        _invincibleTimer = hitInvincibleSeconds;
        currentHealth = Mathf.Max(0f, currentHealth - rockDamage);
        Vector3 pushDir = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized;
        _knockbackVelocity = pushDir * rockKnockbackSpeed;

        if (currentHealth <= 0f)
        {
            Eliminate("生命值歸零！玩家 1 出局！");
        }
    }

    public bool TryConsumeStamina(float amount)
    {
        if (IsEliminated || currentStamina < amount) return false;
        currentStamina -= amount;
        return true;
    }

    private void Eliminate(string reason)
    {
        if (IsEliminated) return;

        IsEliminated = true;
        _windVelocity = Vector3.zero;
        _knockbackVelocity = Vector3.zero;
        _verticalVelocity = 0f;

        Debug.Log($"[Player] {reason}");
        OnPlayerEliminated?.Invoke(reason);
    }
}