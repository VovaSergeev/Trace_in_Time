public sealed partial class StoryOpening
{
    private StoryDialogueData dialogueData;
    private StoryDialogueData Dialogues => dialogueData ??= StoryDialogueData.Load();

    private void ShowStoryPage(string id, bool centered, params (string name, object value)[] tokens)
    {
        var branch = Dialogues.Get(id);
        panel.Show(branch.title, StoryDialogueData.Fill(branch.text, tokens), centered);
    }
}
