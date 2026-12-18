using System;
using System.Globalization;
using UnityEngine;

namespace Thoughtss
{
    internal sealed class ReactionProgress
    {
        private const string Prefix = "Thoughtss.Progress.";
        private const int Smile = 1 << (int)Reaction.Smile;
        private const int Surprise = 1 << (int)Reaction.Surprise;

        public int Total => PlayerPrefs.GetInt(Prefix + "total");
        public int Smiles => PlayerPrefs.GetInt(Prefix + "smiles");
        public int Unlocked => PlayerPrefs.GetInt(Prefix + "unlocked");
        private string Today => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private bool IsToday => PlayerPrefs.GetString(Prefix + "day") == Today;
        public int DailyCount => IsToday ? PlayerPrefs.GetInt(Prefix + "dailyCount") : 0;
        public int DailyReactions => IsToday ? PlayerPrefs.GetInt(Prefix + "dailyReactions") : 0;

        public void Record(Reaction reaction)
        {
            if (reaction == Reaction.Neutral)
                return;

            int bit = 1 << (int)reaction;
            int dailyCount = DailyCount;
            int dailyReactions = DailyReactions;

            PlayerPrefs.SetInt(Prefix + "total", Total + 1);
            if (reaction == Reaction.Smile)
                PlayerPrefs.SetInt(Prefix + "smiles", Smiles + 1);

            PlayerPrefs.SetInt(Prefix + "unlocked", Unlocked | bit);
            PlayerPrefs.SetString(Prefix + "day", Today);
            PlayerPrefs.SetInt(Prefix + "dailyCount", dailyCount + 1);
            PlayerPrefs.SetInt(Prefix + "dailyReactions", dailyReactions | bit);
            PlayerPrefs.Save();
        }

        public string Achievements =>
            Mark(Total > 0, "Есть контакт", "Поймай первую реакцию") + "\n\n" +
            Mark(Smiles >= 5, "Хиханьки", $"Поймай 5 улыбок  {Math.Min(Smiles, 5)}/5") + "\n\n" +
            Mark((Unlocked & (Smile | Surprise)) == (Smile | Surprise),
                "Два вайба", "Улыбнись и удивись");

        public string TodayQuests =>
            Mark(DailyCount >= 3, "Три момента", $"Поймай 3 реакции  {Math.Min(DailyCount, 3)}/3") + "\n\n" +
            Mark((DailyReactions & Smile) != 0, "Улыбочку", "Поймай улыбку") + "\n\n" +
            Mark((DailyReactions & Surprise) != 0, "Что за лор?", "Поймай удивление");

        private static string Mark(bool accomplished, string title, string details)
        {
            string state = accomplished ? "ГОТОВО" : "○";
            return $"{state}   {title}\n<size=27>{details}</size>";
        }
    }
}
