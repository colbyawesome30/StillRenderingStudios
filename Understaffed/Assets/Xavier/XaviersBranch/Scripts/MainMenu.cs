using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public static class LevelSettings
{
    public static float StarsToWin = 4f;
    public static bool EndlessMode = false;
}

public class MainMenu : MonoBehaviour
{
    [System.Serializable]
    public class LevelEntry
    {
        public string sceneName;   // exactly the scene name, e.g. "ArtScene"
        public Image buttonImage;  // the Image on that level's button
        [Range(0.5f, 5f)] public float starsToWin = 4f;   // set per level in the inspector

        public Renderer padRenderer;
        public int padMaterialIndex = 1;

        public Button endlessButton;
    }

    public GameObject levelsUI;
    public GameObject mainMenuUI;
    public GameObject settingsUI;
    public GameObject b1;
    public GameObject b2;
    public GameObject b3;
    public GameObject backToMenuUI;

    public List<LevelEntry> levels;
    public Color completedColor = new Color(0.4f, 0.85f, 0.4f);
    public Color defaultColor = Color.white;

    [Header("RV transition")]
    public LevelRVAnimator rv;

    private bool _transitioning;
    private string _deferredLevel;

    private void EndlessButtons()
    {
        if (levels == null) return;

        foreach (LevelEntry level in levels)
        {
            if (level.endlessButton == null) continue;

            string levelName = level.sceneName;
            level.endlessButton.onClick.AddListener(() => ChooseEndless(levelName));
        }
    }

    private IEnumerator Start()
    {
        EndlessButtons();
        LevelEntry returning = FindLevel(LevelProgress.LastEnteredLevel);
        string newlyCompleted = LevelProgress.NewlyCompletedLevel;
        LevelProgress.LastEnteredLevel = null;
        LevelProgress.NewlyCompletedLevel = null;

        bool playReturn = returning != null && rv != null && returning.padRenderer != null;
        if (playReturn && returning.sceneName == newlyCompleted)
            _deferredLevel = newlyCompleted;

        ChangeUI("mainMenuUI");
        RefreshLevelColors();
        if (!playReturn) yield break;

        rv.HideAtPad(returning.padRenderer);
        yield return rv.GrowAtPad();

        if (_deferredLevel != null)
        {
            LevelEntry done = FindLevel(_deferredLevel);
            _deferredLevel = null;
            if (done != null) ApplyLevelState(done);
        }
    }

    public void ChangeUI(string chosenUI)
    {
        levelsUI.SetActive(chosenUI == "levelsUI");
        mainMenuUI.SetActive(chosenUI == "mainMenuUI");
        settingsUI.SetActive(chosenUI == "settingsUI");
        backToMenuUI.SetActive(false);

        if (chosenUI == "levelsUI")
            RefreshLevelColors();
        
        b1.SetActive(true);
        b2.SetActive(true);
        b3.SetActive(true);
    }

    public void CloseMainMenu()
    {
        settingsUI.SetActive(false);
        mainMenuUI.SetActive(false);
        levelsUI.SetActive(false);
        backToMenuUI.SetActive(true);
        b1.SetActive(false);
        b2.SetActive(false);
        b3.SetActive(false);
    }

    public void RefreshLevelColors()
    {
        foreach (LevelEntry level in levels)
        {
            if (level.sceneName == _deferredLevel) continue;
            ApplyLevelState(level);
        }
    }

    private void ApplyLevelState(LevelEntry level)
    {
        bool complete = LevelProgress.IsComplete(level.sceneName);
        Color color = complete ? completedColor : defaultColor;

        if (level.buttonImage != null) level.buttonImage.color = color;
        SetPadColor(level, color);
        if (level.endlessButton != null) level.endlessButton.interactable = complete;
    }

    private void SetPadColor(LevelEntry level, Color color)
    {
        if (level.padRenderer == null) return;

        Material[] mats = level.padRenderer.materials;
        int i = level.padMaterialIndex;
        if (i < 0 || i >= mats.Length) return;

        Material m = mats[i];
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
    }

    private LevelEntry FindLevel(string levelName)
    {
        if (string.IsNullOrEmpty(levelName) || levels == null) return null;

        foreach (LevelEntry level in levels)
            if (level.sceneName == levelName) return level;
        return null;
    }

    public void OpenLevel(){LevelSettings.EndlessMode = false; SceneManager.LoadScene("ArtScene");}
    public void ChooseLevel(string levelName) => BeginLevel(levelName, false);
    public void ChooseEndless(string levelName) => BeginLevel(levelName, true);

    private void BeginLevel(string levelName, bool endless)
    {
        if (_transitioning) return;
        if (endless && !LevelProgress.IsComplete(levelName)) return;

        LevelEntry entry = FindLevel(levelName);
        if (entry != null) LevelSettings.StarsToWin = entry.starsToWin;
        LevelSettings.EndlessMode = endless;
        _transitioning = true;

        if (entry != null && rv != null && entry.padRenderer != null)
            StartCoroutine(EnterLevelRoutine(entry));
        else
            SceneManager.LoadScene(levelName);
    }

    private IEnumerator EnterLevelRoutine(LevelEntry entry)
    {
        _transitioning = true;
        LevelProgress.LastEnteredLevel = entry.sceneName;

        //Go to the gameplay pad, spin and shrink
        yield return rv.EnterPad(entry.padRenderer);

        SceneManager.LoadScene(entry.sceneName);
    }

    public void QuitGame() => Application.Quit();

    public void ResetSave()
    {
        LevelProgress.ResetAll();
        _deferredLevel = null;
        RefreshLevelColors();
    }
}