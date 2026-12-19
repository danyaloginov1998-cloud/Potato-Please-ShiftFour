using System;
public static class Seats {
    public const int Limit = 4;
    public static bool Owner(ulong local,ulong owner) => local != 0 && local == owner;
    public static bool CanExpand(int current,int gameDefault) => current == 2 && gameDefault == 2;
    public static int Extra(ulong owner, ulong me, ulong incoming, bool kicked, ulong[] steam, ulong[] ids, byte[] slots) {
        if (!Owner(me,owner) || incoming == 0 || incoming == me || kicked ||
            ids.Length < 2 || ids.Length >= Limit || ids.Length != slots.Length ||
            steam.Length <= ids.Length || steam.Length > Limit || Array.IndexOf(steam,incoming)<0 ||
            Array.IndexOf(ids,incoming)>=0 || Array.IndexOf(ids,owner)<0) return -1;
        int taken = 0;
        for(int i=0;i<ids.Length;i++) {
            if (ids[i]==0 || Array.IndexOf(ids,ids[i])!=i || Array.IndexOf(steam,ids[i])<0 ||
                slots[i]>=Limit || (taken & (1<<slots[i]))!=0) return -1;
            taken |= 1<<slots[i];
        }
        for (int i=0;i<Limit;i++) if ((taken & (1<<i))==0) return i;
        return -1;
    }
}
