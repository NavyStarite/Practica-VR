using UnityEngine;

public static class GameScore
{
    const string Key = "HouseGame.HighScore";

    static int high;
    static bool loaded;

    public static int Score { get; private set; }

    public static bool NewHighScore { get; private set; }

    public static int HighScore
    {
        get
        {
            if (!loaded) { high = PlayerPrefs.GetInt(Key, 0); loaded = true; }
            return high;
        }
    }

    public static void ResetRun()
    {
        Score = 0;
        NewHighScore = false;
    }

    public static void Add(int points)
    {
        if (points <= 0) return;
        Score += points;
        if (Score > HighScore)
        {
            high = Score;
            NewHighScore = true;
            PlayerPrefs.SetInt(Key, high);
        }
    }

    public static void Save() { PlayerPrefs.Save(); }
}
