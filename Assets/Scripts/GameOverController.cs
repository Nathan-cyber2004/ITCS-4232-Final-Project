using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GameOverController : MonoBehaviour
{
    private static readonly Color NewHighScoreColor = new Color32(0x4C, 0x6A, 0x7E, 0xFF);
    private static readonly Color NormalGameOverColor = new Color32(0x7E, 0x53, 0x4C, 0xFF);

    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TMP_Text gameOverText;
    [SerializeField] private Image panelImage;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private PlayerMovement player;
    [SerializeField] private GameManager gameManager;
    [SerializeField, Min(0f)] private float gameOverMenuDelay = 3f;

    private bool gameOverSequenceStarted;

    private void Awake()
    {
        if (gameOverPanel == null)
        {
            gameOverPanel = gameObject;
        }

        if (gameManager == null)
        {
            gameManager = FindFirstObjectByType<GameManager>();
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
        }

        if (gameOverText == null)
        {
            gameOverText = FindText("GameOverText", "Game Over Title");
        }

        if (gameOverText == null)
        {
            gameOverText = GetComponentInChildren<TMP_Text>(true);
        }

        if (panelImage == null)
        {
            panelImage = gameOverPanel.GetComponent<Image>();
        }

        if (restartButton == null)
        {
            restartButton = FindButton("RestartButton");
        }

        if (mainMenuButton == null)
        {
            mainMenuButton = FindButton("MainMenuButton");
        }

        if (exitButton == null)
        {
            exitButton = FindButton("ExitButton");
        }

        if (gameManager == null || player == null || gameOverText == null || panelImage == null)
        {
            Debug.LogError("GameOverController is missing a required game-over reference.", this);
            enabled = false;
            return;
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(gameManager.Restart);
            restartButton.onClick.AddListener(gameManager.Restart);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(gameManager.ReturnToMainMenu);
            mainMenuButton.onClick.AddListener(gameManager.ReturnToMainMenu);
        }

        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(gameManager.Exit);
            exitButton.onClick.AddListener(gameManager.Exit);
        }

        gameOverPanel.SetActive(false);
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.Died += HandlePlayerDied;
        }
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Died -= HandlePlayerDied;
        }
    }

    private void HandlePlayerDied()
    {
        if (!gameOverSequenceStarted)
        {
            gameOverSequenceStarted = true;
            StartCoroutine(ShowGameOverAfterDelay());
        }
    }

    private IEnumerator ShowGameOverAfterDelay()
    {
        yield return new WaitForSecondsRealtime(gameOverMenuDelay);
        ShowGameOver();
    }

    private void ShowGameOver()
    {
        bool beatHighScore = gameManager.HasBeatenHighScore;
        gameOverText.text = beatHighScore ? "YOU BEAT THE HIGH SCORE" : "GAME OVER";
        panelImage.color = beatHighScore ? NewHighScoreColor : NormalGameOverColor;
        gameManager.SaveHighScoreIfNeeded();
        gameOverPanel.SetActive(true);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                restartButton != null ? restartButton.gameObject : gameOverPanel);
        }

        Time.timeScale = 0f;
    }

    private TMP_Text FindText(params string[] names)
    {
        TMP_Text[] texts = gameOverPanel.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in texts)
        {
            foreach (string name in names)
            {
                if (text.gameObject.name == name)
                {
                    return text;
                }
            }
        }

        return null;
    }

    private Button FindButton(string objectName)
    {
        Transform buttonTransform = gameOverPanel.transform.Find(objectName);
        return buttonTransform != null ? buttonTransform.GetComponent<Button>() : null;
    }
}
