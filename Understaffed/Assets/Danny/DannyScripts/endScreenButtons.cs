using UnityEngine;
using UnityEngine.SceneManagement;

public class endScreenButtons : MonoBehaviour
{
    public string mainMenuSceneName = "MainMenu";

    // replay current scene
    public void Replay()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void MainMenu()
    {
        Time.timeScale = 1f;
        LevelProgress.OpenLevelSelect = true;
        SceneManager.LoadScene(mainMenuSceneName);
    }
}