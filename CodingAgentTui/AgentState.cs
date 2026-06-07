namespace CodingAgentTui;

public sealed class AgentState
{
    public const int MaxLogLines = 220;

    public List<string> Conversation { get; } = new();
    public List<string> Output { get; } = new();

    public void AppendConversation(string line) => AddLine(Conversation, line);

    public void AppendOutput(string line) => AddLine(Output, line);

    public void AppendOutputBlock(string block)
    {
        if (string.IsNullOrWhiteSpace(block))
        {
            AppendOutput("(empty)");
            return;
        }

        foreach (var line in block.Replace("\r", string.Empty).Split('\n'))
        {
            AppendOutput(line);
        }
    }

    public void Clear()
    {
        Conversation.Clear();
        Output.Clear();
        AppendConversation("Ready. Type /help for commands or ask a coding task.");
        AppendOutput("Output and notes appear here.");
    }

    public void ClearOutput()
    {
        Output.Clear();
    }

    private void AddLine(List<string> target, string line)
    {
        if (target.Count >= MaxLogLines)
        {
            var remove = target.Count - MaxLogLines + 1;
            if (remove > 0)
            {
                target.RemoveRange(0, remove);
            }
        }

        target.Add(line);
    }
}
