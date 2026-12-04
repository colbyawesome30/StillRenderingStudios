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
    public GameObject creditsUI;
    public GameObject b1;
    public GameObject b2;
    public GameObject b3;
    public GameObject backToMenuUI;
    public List<LevelEntry> levels;
    public Color completedColor = new Color(0.4f, 0.85f, 0.4f);
    public Color defaultColor = Color.white;
    [Min(1)] public int alwaysUnlocked = 1;
    public Color lockedColor = Color.black;

    [Header("RV transition")]
    public LevelRVAnimator rv;

    private bool _transitioning;
    private int _pendingUnlockIndex = -1;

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
        int returningIndex = FindLevelIndex(LevelProgress.LastEnteredLevel);
        string newlyCompleted = LevelProgress.NewlyCompletedLevel;
        LevelProgress.LastEnteredLevel = null;
        LevelProgress.NewlyCompletedLevel = null;

        LevelEntry returning = returningIndex >= 0 ? levels[returningIndex] : null;
        bool playReturn = returning != null && rv != null && returning.padRenderer != null;
        if (playReturn && returning.sceneName == newlyCompleted)
            _pendingUnlockIndex = returningIndex;

        bool showMap = LevelProgress.OpenLevelSelect;
        LevelProgress.OpenLevelSelect = false;
        if (showMap) CloseMainMenu();
        else ChangeUI("mainMenuUI");
        RefreshLevelColors();
        if (!playReturn) yield break;
        _transitioning = true;
        rv.HideAtPad(returning.padRenderer);
        yield return rv.GrowAtPad();

        if (_pendingUnlockIndex >= 0)
        {
            _pendingUnlockIndex = -1;
            RefreshLevelColors();
        }
        _transitioning = false;
    }

    private static void Show(GameObject target, bool visible)
    {
        if (target != null) target.SetActive(visible);
    }

    public void ChangeUI(string chosenUI)
    {
        Show(levelsUI, chosenUI == "levelsUI");
        Show(mainMenuUI, chosenUI == "mainMenuUI");
        Show(settingsUI, chosenUI == "settingsUI");
        Show(creditsUI, chosenUI == "creditsUI");
        Show(backToMenuUI, false);

        if (chosenUI == "levelsUI")
            RefreshLevelColors();

        Show(b1, true);
        Show(b2, true);
        Show(b3, true);
    }

    public void OpenCredits() => ChangeUI("creditsUI");
    public void CloseCredits() => ChangeUI("mainMenuUI");

    public void CloseMainMenu()
    {
        Show(settingsUI, false);
        Show(mainMenuUI, false);
        Show(levelsUI, false);
        Show(creditsUI, false);
        Show(backToMenuUI, true);
        Show(b1, false);
        Show(b2, false);
        Show(b3, false);
    }

    public void RefreshLevelColors()
    {
        if (levels == null) return;

        for (int i = 0; i < levels.Count; i++)
            ApplyLevelState(i);
    }

    private int FirstLockedIndex => Mathf.Max(1, alwaysUnlocked);

    private bool IsComplete(int i)
    {
        if (i == _pendingUnlockIndex) return false;
        return LevelProgress.IsComplete(levels[i].sceneName);
    }

    private bool IsUnlocked(int i)
    {
        return i < FirstLockedIndex || IsComplete(i - 1);
    }

    private bool IsUnlockedNow(int i)
    {
        return i < FirstLockedIndex || LevelProgress.IsComplete(levels[i - 1].sceneName);
    }

    private void ApplyLevelState(int i)
    {
        LevelEntry level = levels[i];
        bool unlocked = IsUnlocked(i);
        bool complete = IsComplete(i);

        if (level.buttonImage != null)
        {
            level.buttonImage.color = complete ? completedColor : defaultColor;

            Button button = level.buttonImage.GetComponentInParent<Button>();
            if (button != null) button.interactable = unlocked;
        }

        Color padColor = !unlocked ? lockedColor : (complete ? completedColor : defaultColor);
        SetPadColor(level, padColor);

        if (level.endlessButton != null) level.endlessButton.interactable = unlocked && complete;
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

    private int FindLevelIndex(string levelName)
    {
        if (string.IsNullOrEmpty(levelName) || levels == null) return -1;

        for (int i = 0; i < levels.Count; i++)
            if (levels[i].sceneName == levelName) return i;
        return -1;
    }

    public void OpenLevel()
    {
        LevelSettings.EndlessMode = false;
        LevelProgress.OpenLevelSelect = true;
        SceneManager.LoadScene("ArtScene");
    }
    public void ChooseLevel(string levelName) => BeginLevel(levelName, false);
    public void ChooseEndless(string levelName) => BeginLevel(levelName, true);

    private void BeginLevel(string levelName, bool endless)
    {
        if (_transitioning){return;}
        int index = FindLevelIndex(levelName);
        if (index >= 0 && !IsUnlockedNow(index)){return;}
        if (endless && !LevelProgress.IsComplete(levelName)){return;}
        if (!Application.CanStreamedLevelBeLoaded(levelName)){return;}

        LevelEntry entry = index >= 0 ? levels[index] : null;
        if (entry != null) LevelSettings.StarsToWin = entry.starsToWin;
        LevelSettings.EndlessMode = endless;
        LevelProgress.OpenLevelSelect = true;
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
        _pendingUnlockIndex = -1;
        LevelProgress.ResetAll();
        RefreshLevelColors();
    }
}