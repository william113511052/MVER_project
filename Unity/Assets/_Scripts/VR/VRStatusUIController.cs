using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VRStatusUIController : MonoBehaviour
{
    public enum HudLayoutMode
    {
        PreGameCenter,   // 遊戲開始前：正中央顯示開始提示，其餘 UI 保持在正確位置
        CountdownCenter, // 倒數 3-2-1：正中央顯示大數字
        InGame,          // 開始後：風場警示移至正上方偏下
        GameOverCenter   // 結束後：勝負結果大字顯示在正中央
    }

    [Header("資料來源")]
    public PlayerStatusAndCollision playerStatus;
    public float remainingTime = 90f;
    public bool isTimerRunning = false;

    [Header("UI 元件")]
    public Slider healthSlider;
    public Slider staminaSlider;
    public TMP_Text timerText;
    public TMP_Text alertText;

    [Header("固定 UI 位置（以正前方為 0,0；Scale 0.001 時 100px = 10cm）")]
    public Vector2 timerTopPos = new Vector2(0f, 280f);        // 剩餘時間：正上方
    public Vector2 healthBottomLeftPos = new Vector2(-320f, -210f);  // 血條：左下方
    public Vector2 staminaBottomLeftPos = new Vector2(-320f, -245f); // 體力條：左下方

    [Header("提示／勝負文字位置")]
    public Vector2 centerAlertPos = Vector2.zero;              // 開局、3-2-1、勝負：正中央
    public Vector2 inGameWindAlertPos = new Vector2(0f, 210f); // 遊戲中風場警告：正上方偏下

    [Header("字體大小")]
    public float preGameAlertFontSize = 52f;
    public float countdownFontSize = 140f;
    public float inGameAlertFontSize = 38f;
    public float gameOverAlertFontSize = 58f;
    public float timerFontSize = 46f;

    private float _initialTime;

    private void Awake()
    {
        _initialTime = remainingTime;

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

        if (alertText != null)
        {
            alertText.alignment = TextAlignmentOptions.Center;
            alertText.rectTransform.sizeDelta = new Vector2(850f, 240f);
        }
        if (timerText != null)
        {
            timerText.alignment = TextAlignmentOptions.Center;
            timerText.fontSize = timerFontSize;
            timerText.rectTransform.sizeDelta = new Vector2(360f, 80f);
        }
    }

    public void SetLayoutMode(HudLayoutMode mode)
    {
        // 時間永遠在正上方，血條與體力條永遠在左下方
        SetElement(timerText, true, timerTopPos);
        SetElement(healthSlider, true, healthBottomLeftPos);
        SetElement(staminaSlider, true, staminaBottomLeftPos);

        switch (mode)
        {
            case HudLayoutMode.PreGameCenter:
                SetElement(alertText, true, centerAlertPos);
                if (alertText != null) alertText.fontSize = preGameAlertFontSize;
                break;

            case HudLayoutMode.CountdownCenter:
                SetElement(alertText, true, centerAlertPos);
                if (alertText != null) alertText.fontSize = countdownFontSize;
                break;

            case HudLayoutMode.InGame:
                SetElement(alertText, true, inGameWindAlertPos);
                if (alertText != null) alertText.fontSize = inGameAlertFontSize;
                break;

            case HudLayoutMode.GameOverCenter:
                SetElement(alertText, true, centerAlertPos);
                if (alertText != null) alertText.fontSize = gameOverAlertFontSize;
                break;
        }
    }

    private void SetElement(Component comp, bool visible, Vector2 anchoredPos)
    {
        if (comp == null) return;
        comp.gameObject.SetActive(visible);
        if (comp.transform is RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
        }
    }

    public void ResetTimer()
    {
        remainingTime = _initialTime;
        isTimerRunning = false;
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