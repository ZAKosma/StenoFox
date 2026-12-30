using System;

public sealed class Session {
    readonly System.Text.StringBuilder pending=new System.Text.StringBuilder();
    public string Pending {get{return pending.ToString();}}
    public bool Held, Buffered;
    bool inserted;
    public void SetFinal(string text){
        if(!Buffered||inserted)throw new InvalidOperationException();
        pending.Clear();pending.Append(text);
    }
    public void Add(string phrase) {
        phrase = phrase.Trim();
        if (phrase.Length == 0) return;
        if ((pending.Length > 0 || inserted) && ".,;:!?".IndexOf(phrase[0]) < 0)
            pending.Append(" ");
        pending.Append(phrase);
    }
    public void Flush(bool final, Func<string,int> send) {
        if (Held || pending.Length == 0 || (Buffered && !final)) return;
        int count = send(Pending);
        inserted |= count > 0;
        pending.Remove(0,count);
        Held = pending.Length > 0;
    }
}
