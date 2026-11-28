using System;
using System.Globalization;
using UnityEngine;

[Serializable]
internal sealed class StoryDialogueData
{
    [Serializable]
    internal sealed class Line
    {
        public string title;
        public string text;
    }

    [Serializable]
    internal sealed class Choice
    {
        public string id;
        public string text;
    }

    [Serializable]
    internal sealed class Branch
    {
        public string id;
        public string title;
        public string text;
        public Line[] lines;
        public Choice[] answers;

        internal string Answer(string key)
        {
            foreach (var answer in answers)
                if (answer.id == key) return answer.text;

            throw new InvalidOperationException($"Missing dialogue answer {id}/{key}.");
        }
    }

    public Branch[] branches;

    internal Branch Get(string id)
    {
        foreach (var branch in branches)
            if (branch.id == id) return branch;

        throw new InvalidOperationException($"Missing dialogue branch {id}.");
    }

    internal static StoryDialogueData Load()
    {
        var asset = Resources.Load<TextAsset>("StoryDialogue");
        if (asset == null) throw new InvalidOperationException("Missing StoryDialogue resource.");
        return JsonUtility.FromJson<StoryDialogueData>(asset.text);
    }

    internal static string Fill(string template, params (string name, object value)[] tokens)
    {
        foreach (var (name, value) in tokens)
            template = template.Replace("{" + name + "}", Convert.ToString(value, CultureInfo.CurrentCulture));
        return template;
    }
}
