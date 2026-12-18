using System;
using UnityEngine;

namespace Thoughtss
{
    internal sealed class MemePhrases
    {
        [Serializable]
        private sealed class Banks
        {
            public string[] neutral = Array.Empty<string>();
            public string[] smile = Array.Empty<string>();
            public string[] surprise = Array.Empty<string>();
            public string[] anger = Array.Empty<string>();
            public string[] sadness = Array.Empty<string>();
            public string[] fear = Array.Empty<string>();
            public string[] disgust = Array.Empty<string>();
        }

        private readonly Banks banks;
        private readonly int[] last = { -1, -1, -1, -1, -1, -1, -1 };

        public MemePhrases(TextAsset source)
        {
            banks = JsonUtility.FromJson<Banks>(source.text);
        }

        public string Next(Reaction reaction)
        {
            string[] phrases = reaction switch
            {
                Reaction.Smile => banks.smile,
                Reaction.Surprise => banks.surprise,
                Reaction.Anger => banks.anger,
                Reaction.Sadness => banks.sadness,
                Reaction.Fear => banks.fear,
                Reaction.Disgust => banks.disgust,
                _ => banks.neutral
            };

            if (phrases.Length == 0)
                return Label(reaction);
            if (phrases.Length == 1)
                return phrases[0];

            int group = (int)reaction;
            int previous = last[group];
            int index = UnityEngine.Random.Range(0, phrases.Length - (previous < 0 ? 0 : 1));
            if (previous >= 0 && index >= previous)
                index++;

            last[group] = index;
            return phrases[index];
        }

        public static string Label(Reaction reaction) => reaction switch
        {
            Reaction.Smile => "Улыбка",
            Reaction.Surprise => "Удивление",
            Reaction.Anger => "Злость",
            Reaction.Sadness => "Грусть",
            Reaction.Fear => "Испуг",
            Reaction.Disgust => "Отвращение",
            _ => "Спокойно"
        };
    }
}
