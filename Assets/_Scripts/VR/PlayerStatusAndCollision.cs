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

    [Header("場地邊界限制 (L = 16 -> +-8)")]
    public float arenaHalfSize = 8f;
    public float wallPadding = 0.35f;

    [Header("滾石與風場參數")]
    public float rockDamage = 25f;
    public float rockKnockbackSpeed = 6f;

    private CharacterController _cc;
    private Vector3 _externalVelocity;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        currentHealth = maxHealth;
        currentStamina = maxStamina;
    }

    private void Update()
    {
        if (currentStamina < maxStamina)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenPerSec * Time.deltaTime);
        }

        if (_externalVelocity.sqrMagnitude > 0.01f)
        {
            _cc.Move(_externalVelocity * Time.deltaTime);
            _externalVelocity = Vector3.Lerp(_externalVelocity, Vector3.zero, 8f * Time.deltaTime);
        }

        ClampInsideArena();
    }

    public void ApplyWindForce(Vector3 windDirection, float forceSpeed)
    {
        Vector3 dir = new Vector3(windDirection.x, 0f, windDirection.z).normalized;
        _externalVelocity = dir * forceSpeed;
    }

    public void TakeRockHit(Vector3 hitDirection)
    {
        currentHealth = Mathf.Max(0f, currentHealth - rockDamage);
        Vector3 pushDir = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized;
        _externalVelocity = pushDir * rockKnockbackSpeed;
    }

    public bool TryConsumeStamina(float amount)
    {
        if (currentStamina < amount) return false;
        currentStamina -= amount;
        return true;
    }

    private void ClampInsideArena()
    {
        float limit = arenaHalfSize - wallPadding;
        Vector3 pos = transform.position;
        float clampedX = Mathf.Clamp(pos.x, -limit, limit);
        float clampedZ = Mathf.Clamp(pos.z, -limit, limit);

        if (!Mathf.Approximately(clampedX, pos.x) || !Mathf.Approximately(clampedZ, pos.z))
        {
            Vector3 delta = new Vector3(clampedX - pos.x, 0f, clampedZ - pos.z);
            _cc.Move(delta);
        }
    }
}