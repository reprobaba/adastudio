using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio.LocalCore;

// Public protocol v1. Model adapters see values, never HWNDs, credentials or the UI dispatcher.
public enum TurnOrigin { Keyboard, Speech, SavedTask }
public enum Permission { ReadOnly, LocalPreference, Confirmation, SourceAndConfirmation }
public enum Outcome { Verified, Presented, NeedsClarification, Denied, Cancelled, Failed }
public sealed record ConversationTurn(string Role, string Text);
public sealed record ScreenImage(byte[] Jpeg, int Width, int Height, DateTimeOffset CapturedAt);
public sealed record SpeechInput(string Text, bool Final, double? Confidence);
public sealed record Personality(string Address="sen",string Tone="balanced",string Length="auto");
public sealed record ToolCall(string Name, string Value="", int X=0, int Y=0);
public sealed record ToolResult(string Name, Outcome Status, string Message, bool IsPrivate=false);
public sealed record ToolInfo(string Name,string Parameters,Permission Permission);
public sealed record EngineRequest(Guid TurnId,string Message,TurnOrigin Origin,Personality Style,
    IReadOnlyList<ConversationTurn> History,IReadOnlyList<string> Notes,ScreenImage Screen,
    ToolCall Intent,IReadOnlyList<ToolResult> Results,string Document=null);
public sealed record EngineReply(string Text,ToolCall Proposal=null);
public interface IAssistantEngine
{
    Task<EngineReply> ReplyAsync(EngineRequest turn,CancellationToken cancellationToken);
}
public interface ISpeechRenderer
{
    Task<(byte[] Pcm16,int SampleRate)> RenderAsync(string text,string voice,int rate,int pitch,CancellationToken token);
}
public interface IIntentResolver { ToolCall Resolve(string utterance); }
public sealed class TurkishResolver : IIntentResolver
{
    public ToolCall Resolve(string utterance)=>Intent.Parse(utterance)?.Call;
}
public static class ToolCatalog
{
    public const int Version=1;
    public static IReadOnlyList<ToolInfo> All {get;}=Array.AsReadOnly<ToolInfo>([
        new("open","value: notepad | mspaint | calc",Permission.Confirmation),
        new("close","value: notepad | mspaint | calc",Permission.SourceAndConfirmation),
        new("read","",Permission.SourceAndConfirmation),new("press_named","value: label",Permission.SourceAndConfirmation),
        new("click_at","x, y: preview pixels",Permission.SourceAndConfirmation),
        new("write_text","value: replacement",Permission.SourceAndConfirmation),
        new("copy","",Permission.SourceAndConfirmation),new("move","",Permission.SourceAndConfirmation),
        new("file_read","",Permission.SourceAndConfirmation),new("list","",Permission.SourceAndConfirmation),
        new("url","value: HTTPS",Permission.Confirmation),new("research","value: search text",Permission.Confirmation),
        new("system","value: summary | memory | battery | disk | uptime",Permission.ReadOnly),
        new("volume_status","",Permission.ReadOnly),
        new("memory_search","value: search text",Permission.ReadOnly),new("task_search","value: search text",Permission.ReadOnly),
        new("volume","value: 0..100 | up | down",Permission.LocalPreference),
        new("navigate","value: home | settings | memory | history | chat | profile | tasks",Permission.ReadOnly),
        new("memory_add","value: note",Permission.Confirmation),new("task_add","value: task",Permission.Confirmation),
        new("memory_list","",Permission.ReadOnly),new("task_list","",Permission.ReadOnly)
    ]);
    // A model may only repeat a locally resolved request, with identical arguments. Approval is separate.
    public static bool MatchesUserRequest(ToolCall proposal,string humanText)=>
        proposal!=null && All.Any(t=>t.Name==proposal.Name) && proposal==new TurkishResolver().Resolve(humanText);
}
