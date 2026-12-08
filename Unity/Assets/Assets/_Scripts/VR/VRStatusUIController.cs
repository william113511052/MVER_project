using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VRStatusUIController : MonoBehaviour
{
    [Header("資料來源")]
    public PlayerStatusAndCollision playerStatus;
    public float remainingTime = 90f;
    public bool isTimerRunning = true;

    [Header("UI 元件")]
    public Slider healthSlider;
    public Slider staminaSlider;
    public TMP_Text timerText;
    public TMP_Text alertText;

    private void Awake()
    {
        if (playerStatus == null)
        {
            playerStatus = FindFirstObjectByType<PlayerStatusAndCollision>();
        }

        if (healthSlider == null)
        {
            healthSlider = FindChildComponent<Slider>("HealthSlider");
        }

        if (staminaSlider == null)
        {
            staminaSlider = FindChildComponent<Slider>("StaminaSlider");
        }

        if (timerText == null)
        {
            timerText = FindChildComponent<TMP_Text>("TimerText");
        }

        if (alertText == null)
        {
            alertText = FindChildComponent<TMP_Text>("AlertText");
        }

        if (playerStatus == null || healthSlider == null || staminaSlider == null || timerText == null || alertText == null)
        {
            Debug.LogWarning("[VRStatusUIController] 部分 UI 或玩家參考仍未綁定，請檢查 Inspector 設定。");
        }
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        foreach (T comp in GetComponentsInChildren<T>(true))
        {
            if (comp.gameObject.name == childName)
            {
                return comp;
            }
        }
        return null;
    }

    private void Update()
    {
        if (playerStatus != null)
        {
            if (healthSlider != null)
            {
                healthSlider.maxValue = playerStatus.maxHealth;
                healthSlider.value = playerStatus.currentHealth;
            }

            if (staminaSlider != null)
            {
                staminaSlider.maxValue = playerStatus.maxStamina;
                staminaSlider.value = playerStatus.currentStamina;
            }
        }

        if (isTimerRunning)
        {
            remainingTime = Mathf.Max(0f, remainingTime - Time.deltaTime);
        }

        if (timerText != null)
        {
            int sec = Mathf.CeilToInt(remainingTime);
            int mins = sec / 60;
            int remSec = sec % 60;
            timerText.text = $"{mins:00}:{remSec:00}";
        }
    }

    public void SetAlertMessage(string message, Color textColor)
    {
        if (alertText == null) return;
        alertText.text = message;
        alertText.color = textColor;
    }

    public void ClearAlertMessage()
    {
        if (alertText == null) return;
        alertText.text = string.Empty;
    }
}