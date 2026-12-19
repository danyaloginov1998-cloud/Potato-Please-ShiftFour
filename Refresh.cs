public sealed class Refresh {
    private ulong room;
    private long due, last;
    private int remaining;
    public void Start(ulong lobby,long now) {
        if(lobby==0)return;
        if(lobby!=room)last=0;
        room=lobby;
        due=now+1200;
        remaining=2;
    }
    public void Clear(){room=0;remaining=0;last=0;}
    public bool Take(ulong lobby,long now,bool manual) {
        if(lobby==0 || lobby!=room) {Clear();return false;}
        if(now<last)return false;
        if(manual) {last=now+3000;return true;}
        if(remaining==0||now<due)return false;
        remaining--; due=now+4000; last=now+1000;return true;
    }
}
