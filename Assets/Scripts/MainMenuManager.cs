using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [SerializeField] private GameObject tutorialPanel;

    void Start()
    {
        tutorialPanel.SetActive(false);
    }

    public void StartGame()
    {
        SceneManager.LoadScene("MainScene");
    }

    public void ExitGame()
    {
        Application.Quit();
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // Stop play mode in editor
        #endif
    }

    public void DisplayTutorial()
    {
        tutorialPanel.SetActive(true);
    }

    public void ExitTutorial()
    {
        tutorialPanel.SetActive(false);
    }

}
