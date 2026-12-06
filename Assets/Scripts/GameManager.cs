using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    private static readonly string[] DifficultyNames =
    {
        "Very Easy",
        "Easy",
        "Medium",
        "Hard",
        "Very Hard",
        "Brutal"
    };

    [SerializeField] private SpawnManager spawnManager;
    [SerializeField] private TMP_Text difficultyText;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private TMP_Text totalCoinsText;
    [SerializeField, Min(1f)] private float secondsPerDifficulty = 30f;
    [SerializeField] private TMP_Text currentScoreText;
    [SerializeField] private TMP_Text gameOverScoreText;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField, Min(0)] private int startingHighScore;
    [Header("Upgrade Panel")]
    [SerializeField] private RectTransform upgradePanel;
    [SerializeField] private Button healthUpgradeButton;
    [SerializeField] private Button movementUpgradeButton;
    [SerializeField] private Button fireRateUpgradeButton;
    [SerializeField] private Button dashUpgradeButton;
    [SerializeField] private Button ammoUpgradeButton;
    [SerializeField] private Vector2 upgradePanelVisiblePosition =
        new Vector2(610.434814f, -46.956543f);
    [SerializeField, Min(0.01f)] private float upgradePanelSlideDuration = 0.65f;
    [SerializeField, Min(1f)] private float upgradeCostMultiplier = 1.5f;

    [Header("Upgrade Prices")]
    [SerializeField, Min(1)] private int healthUpgradeBaseCost = 3;
    [SerializeField, Min(1)] private int movementUpgradeBaseCost = 3;
    [SerializeField, Min(1)] private int fireRateUpgradeBaseCost = 3;
    [SerializeField, Min(1)] private int dashUpgradeBaseCost = 3;
    [SerializeField, Min(1)] private int ammoUpgradeBaseCost = 3;

    private PlayerMovement player;
    private int difficultyIndex;
    private float timeUntilNextDifficulty;
    private int currentScore;
    private int previousHighScore;
    private Vector2 upgradePanelHiddenPosition;
    private Coroutine upgradePanelSlide;
    private bool upgradePanelShouldShow;
    private int healthUpgradePurchases;
    private int movementUpgradePurchases;
    private int fireRateUpgradePurchases;
    private int dashUpgradePurchases;
    private int ammoUpgradePurchases;

    public int CurrentLevel => difficultyIndex + 1;
    public int CurrentScore => currentScore;
    public int PreviousHighScore => previousHighScore;
    public bool HasBeatenHighScore => currentScore > previousHighScore;

    private void Awake()
    {
        if (spawnManager == null)
        {
            spawnManager = FindFirstObjectByType<SpawnManager>();
        }

        player = FindFirstObjectByType<PlayerMovement>();
        FindUpgradePanelReferences();
        previousHighScore = Mathf.Max(
            startingHighScore,
            PlayerPrefs.GetInt("TanksRUsHighScore", startingHighScore));

        if (currentScoreText == null)
        {
            GameObject scoreObject = GameObject.Find("CurrentScoreText");
            if (scoreObject == null)
            {
                scoreObject = GameObject.Find("ScoreText");
            }

            if (scoreObject != null)
            {
                currentScoreText = scoreObject.GetComponent<TMP_Text>();
            }
        }

        if (gameOverScoreText == null)
        {
            GameObject gameOverScoreObject = GameObject.Find("GameOverScreen");
            if (gameOverScoreObject != null)
            {
                Transform scoreTransform = gameOverScoreObject.transform.Find("CurrentScoreText");
                if (scoreTransform != null)
                {
                    gameOverScoreText = scoreTransform.GetComponent<TMP_Text>();
                }
            }
        }

        if (highScoreText == null)
        {
            GameObject highScoreObject = GameObject.Find("HighScoreText");
            if (highScoreObject != null)
            {
                highScoreText = highScoreObject.GetComponent<TMP_Text>();
            }
        }

        if (difficultyText == null)
        {
            GameObject difficultyObject = GameObject.Find("Difficulty");
            if (difficultyObject != null)
            {
                difficultyText = difficultyObject.GetComponent<TMP_Text>();
            }
        }

        if (countdownText == null)
        {
            GameObject timerObject = GameObject.Find("Timer");
            if (timerObject != null)
            {
                countdownText = timerObject.GetComponent<TMP_Text>();
            }
        }

        if (spawnManager == null)
        {
            Debug.LogError("GameManager requires a SpawnManager.", this);
        }

        if (difficultyText == null)
        {
            Debug.LogError("GameManager could not find the difficulty text UI.", this);
        }

        if (countdownText == null)
        {
            Debug.LogError("GameManager could not find the countdown text UI.", this);
        }

        if (player == null)
        {
            Debug.LogError("GameManager could not find the player.", this);
        }

        if (secondsPerDifficulty <= 0f)
        {
            Debug.LogError("Difficulty interval must be greater than zero. Using 30 seconds.", this);
            secondsPerDifficulty = 30f;
        }

        if (upgradePanel != null)
        {
            // Derive the offscreen position from actual canvas dimensions.
            upgradePanelHiddenPosition = GetOffscreenRightPosition();
            upgradePanel.anchoredPosition = upgradePanelHiddenPosition;
            ConfigureUpgradeButtons();
        }
    }

    private void Start()
    {
        timeUntilNextDifficulty = secondsPerDifficulty;
        ApplyDifficulty();
        UpdateCountdownText();
        UpdateScoreText();
        RefreshUpgradePanel();
    }

    private void Update()
    {
        if (difficultyIndex >= DifficultyNames.Length - 1)
        {
            return;
        }

        timeUntilNextDifficulty -= Time.deltaTime;
        while (timeUntilNextDifficulty <= 0f && difficultyIndex < DifficultyNames.Length - 1)
        {
            timeUntilNextDifficulty += secondsPerDifficulty;
            difficultyIndex++;
            ApplyDifficulty();
        }

        UpdateCountdownText();
    }

    private void ApplyDifficulty()
    {
        if (difficultyText != null)
        {
            difficultyText.text = DifficultyNames[difficultyIndex];
        }

        if (spawnManager != null)
        {
            spawnManager.SetDifficultyLevel(difficultyIndex + 1);
        }

        RefreshUpgradePanel();
    }

    private void UpdateCountdownText()
    {
        if (countdownText == null)
        {
            return;
        }

        if (difficultyIndex >= DifficultyNames.Length - 1)
        {
            countdownText.text = "MAX";
            return;
        }

        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(timeUntilNextDifficulty));
        countdownText.text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    public void UpdateTotalCoinsText(int totalCoins)
    {
        if (totalCoinsText != null)
        {
            totalCoinsText.text = totalCoins.ToString();
        }

        RefreshUpgradePanel();
    }

    public void RefreshUpgradePanelAvailability()
    {
        RefreshUpgradePanel();
    }

    public void RegisterEnemyKill(EnemyController enemy)
        {
            if (enemy == null)
            {
                Debug.LogError("Cannot score a null enemy.", this);
                return;
            }

            int points = enemy.KillSource == "Dash"
                ? 100
                : enemy.KillSource.IndexOf("Deagle", StringComparison.OrdinalIgnoreCase) >= 0
                    ? 75
                    : enemy.KillSource.IndexOf("Sawed", StringComparison.OrdinalIgnoreCase) >= 0
                        || enemy.KillSource.IndexOf("Shotgun", StringComparison.OrdinalIgnoreCase) >= 0
                        ? 50
                        : enemy.KillSource.IndexOf("P90", StringComparison.OrdinalIgnoreCase) >= 0
                            ? 10
                            : 0;

            currentScore += points;
            UpdateScoreText();
        }

        public void SaveHighScoreIfNeeded()
        {
            if (!HasBeatenHighScore)
            {
                return;
            }

            PlayerPrefs.SetInt("TanksRUsHighScore", currentScore);
            PlayerPrefs.Save();
            if (highScoreText != null)
            {
                highScoreText.text = $"High Score: {currentScore}";
            }
        }

        private void UpdateScoreText()
        {
            if (currentScoreText != null)
            {
                currentScoreText.text = $"Current Score: {currentScore}";
            }

            if (gameOverScoreText != null)
            {
                gameOverScoreText.text = $"Current Score: {currentScore}";
            }

            if (highScoreText != null)
            {
                highScoreText.text = $"High Score: {previousHighScore}";
            }
    }

    public void PurchaseMaxHealthUpgrade()
    {
        PurchaseUpgrade(healthUpgradeBaseCost, healthUpgradePurchases, player => player.UpgradeMaxHealth(), () => healthUpgradePurchases++);
    }

    public void PurchaseMovementSpeedUpgrade()
    {
        PurchaseUpgrade(movementUpgradeBaseCost, movementUpgradePurchases, player => player.UpgradeMovementSpeed(), () => movementUpgradePurchases++);
    }

    public void PurchaseFireRateUpgrade()
    {
        PurchaseUpgrade(fireRateUpgradeBaseCost, fireRateUpgradePurchases, player => player.UpgradeFireRate(), () => fireRateUpgradePurchases++);
    }

    public void PurchaseDashUpgrade()
    {
        PurchaseUpgrade(dashUpgradeBaseCost, dashUpgradePurchases, player => player.UpgradeDashCooldown(), () => dashUpgradePurchases++);
    }

    public void PurchaseMaxAmmoUpgrade()
    {
        PurchaseUpgrade(ammoUpgradeBaseCost, ammoUpgradePurchases, player => player.UpgradeMaxAmmo(), () => ammoUpgradePurchases++);
    }

    private void PurchaseUpgrade(int baseCost, int purchases, Func<PlayerMovement, bool> applyUpgrade, Action recordPurchase)
    {
        if (player == null)
        {
            Debug.LogError("Cannot purchase an upgrade because the player is unavailable.", this);
            return;
        }

        int cost = GetUpgradeCost(baseCost, purchases);
        if (player.totalCoinsCollected < cost)
        {
            Debug.Log($"Upgrade costs {cost} coins; the player has {player.totalCoinsCollected}.", this);
            return;
        }

        if (!applyUpgrade(player))
        {
            return;
        }

        player.totalCoinsCollected -= cost;
        recordPurchase();
        UpdateTotalCoinsText(player.totalCoinsCollected);
    }

    private void FindUpgradePanelReferences()
    {
        if (upgradePanel == null)
        {
            GameObject panelObject = GameObject.Find("UpgradePanel");
            if (panelObject != null)
            {
                upgradePanel = panelObject.GetComponent<RectTransform>();
            }
        }

        if (upgradePanel == null)
        {
            Debug.LogError("GameManager could not find the UpgradePanel.", this);
            return;
        }

        healthUpgradeButton = FindUpgradeButton("HealthUpgradeButton", healthUpgradeButton);
        movementUpgradeButton = FindUpgradeButton("MovementUpgradeButton", movementUpgradeButton);
        fireRateUpgradeButton = FindUpgradeButton("FireRateUpgradeButton", fireRateUpgradeButton);
        dashUpgradeButton = FindUpgradeButton("DashUpgradeButton", dashUpgradeButton);
        ammoUpgradeButton = FindUpgradeButton("AmmoUpgradeButton", ammoUpgradeButton);
    }

    private Button FindUpgradeButton(string objectName, Button assignedButton)
    {
        if (assignedButton != null)
        {
            return assignedButton;
        }

        Transform buttonTransform = upgradePanel.Find(objectName);
        return buttonTransform != null ? buttonTransform.GetComponent<Button>() : null;
    }

    private void ConfigureUpgradeButtons()
    {
        ConfigureUpgradeButton(healthUpgradeButton, PurchaseMaxHealthUpgrade);
        ConfigureUpgradeButton(movementUpgradeButton, PurchaseMovementSpeedUpgrade);
        ConfigureUpgradeButton(fireRateUpgradeButton, PurchaseFireRateUpgrade);
        ConfigureUpgradeButton(dashUpgradeButton, PurchaseDashUpgrade);
        ConfigureUpgradeButton(ammoUpgradeButton, PurchaseMaxAmmoUpgrade);
    }

    private void ConfigureUpgradeButton(Button button, UnityEngine.Events.UnityAction purchase)
    {
        if (button == null)
        {
            Debug.LogError("An upgrade button could not be found.", this);
            return;
        }

        button.onClick.RemoveListener(purchase);
        button.onClick.AddListener(purchase);
    }

    private void RefreshUpgradePanel()
    {
        if (upgradePanel == null || player == null)
        {
            return;
        }

        bool canPurchaseAnyUpgrade =
            CanPurchaseUpgrade(healthUpgradeBaseCost, healthUpgradePurchases, player.CanRestoreHealth()) ||
            CanPurchaseUpgrade(movementUpgradeBaseCost, movementUpgradePurchases, true) ||
            CanPurchaseUpgrade(fireRateUpgradeBaseCost, fireRateUpgradePurchases, true) ||
            CanPurchaseUpgrade(dashUpgradeBaseCost, dashUpgradePurchases, player.CanUpgradeDashCooldown()) ||
            CanPurchaseUpgrade(ammoUpgradeBaseCost, ammoUpgradePurchases, player.CanUpgradeMaxAmmo());

        UpdateUpgradeCostText(healthUpgradeButton, healthUpgradeBaseCost, healthUpgradePurchases);
        UpdateUpgradeCostText(movementUpgradeButton, movementUpgradeBaseCost, movementUpgradePurchases);
        UpdateUpgradeCostText(fireRateUpgradeButton, fireRateUpgradeBaseCost, fireRateUpgradePurchases);
        UpdateUpgradeCostText(dashUpgradeButton, dashUpgradeBaseCost, dashUpgradePurchases);
        UpdateUpgradeCostText(ammoUpgradeButton, ammoUpgradeBaseCost, ammoUpgradePurchases);

        if (canPurchaseAnyUpgrade != upgradePanelShouldShow)
        {
            SlideUpgradePanel(canPurchaseAnyUpgrade);
        }
    }

    private bool CanPurchaseUpgrade(int baseCost, int purchases, bool canApply)
    {
        return canApply && player.totalCoinsCollected >= GetUpgradeCost(baseCost, purchases);
    }

    private int GetUpgradeCost(int baseCost, int purchases)
    {
        return Mathf.Max(1, Mathf.CeilToInt(baseCost * Mathf.Pow(upgradeCostMultiplier, purchases)));
    }

    private void UpdateUpgradeCostText(Button button, int baseCost, int purchases)
    {
        if (button == null) return;
        TMP_Text[] texts = button.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].name == "TotalCost")
            {
                texts[i].text = GetUpgradeCost(baseCost, purchases).ToString();
                return;
            }
        }
    }

    private Vector2 GetOffscreenRightPosition()
    {
        RectTransform parent = upgradePanel.parent as RectTransform;
        float parentWidth = parent != null ? parent.rect.width : Screen.width;
        float panelWidth = upgradePanel.rect.width;
        // Anchors can stretch the panel across its parent, so account for both
        // extents to guarantee every part clears the right edge.
        float travel = parentWidth * 0.5f + panelWidth * 0.5f + 32f;
        return upgradePanelVisiblePosition + Vector2.right * travel;
    }

    private void SlideUpgradePanel(bool show)
    {
        upgradePanelShouldShow = show;
        if (upgradePanelSlide != null)
        {
            StopCoroutine(upgradePanelSlide);
        }

        Vector2 targetPosition = show
            ? upgradePanelVisiblePosition
            : GetOffscreenRightPosition();
        upgradePanelSlide = StartCoroutine(SlideUpgradePanelTo(targetPosition));
    }

    private IEnumerator SlideUpgradePanelTo(Vector2 targetPosition)
    {
        Vector2 startPosition = upgradePanel.anchoredPosition;
        float elapsed = 0f;
        while (elapsed < upgradePanelSlideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / upgradePanelSlideDuration));
            upgradePanel.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, progress);
            yield return null;
        }

        upgradePanel.anchoredPosition = targetPosition;
        upgradePanelSlide = null;
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void Exit()
    {
        Time.timeScale = 1f;
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}
