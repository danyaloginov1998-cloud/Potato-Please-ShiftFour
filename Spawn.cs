using System;
public sealed class SpawnWindow {
    public const float Radius=0.46f;
    long until;
    bool done=true;
    public void Reset(){done=true;}
    public void Begin(long now) {until=now+12000;done=false;}
    public bool Active(long now){return !done && now<=until;}
    public bool Try(long now,int count,int slot,int other,bool moving,bool grounded,float dx,float dy,float dz) {
        if(!Active(now))return false;
        if(moving){done=true;return false;}
        if(!grounded||count<3||count>4||slot<2||slot>=4||other<0||other>=slot)return false;
        if(!(Math.Abs(dy)<0.6f && dx*dx+dz*dz<Radius*Radius))return false;
        done=true;return true;
    }
}
