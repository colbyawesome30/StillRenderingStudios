using System;
using UnityEngine;

public static class LevelProgress
{
    public static event Action ProgressReset;
    public static string LastEnteredLevel;
    public static string NewlyCompletedLevel;
    public static bool OpenLevelSelect;

    private static string Key(string levelName) => "Completed_" + levelName;

    public static void MarkComplete(string levelName)
    {
        if (!IsComplete(levelName)) NewlyCompletedLevel = levelName;

        PlayerPrefs.SetInt(Key(levelName), 1);
        PlayerPrefs.Save();
    }

    public static bool IsComplete(string levelName) => PlayerPrefs.GetInt(Key(levelName), 0) == 1;

    public static void ResetAll()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        LastEnteredLevel = null;
        NewlyCompletedLevel = null;
        OpenLevelSelect = false;

        ProgressReset?.Invoke();
    }
}