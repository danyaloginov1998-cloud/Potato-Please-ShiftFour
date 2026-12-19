using System;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using PotatoPeeler;
using PotatoPeeler.Net;
using UnityEngine.InputSystem;
using SM=Steamworks.SteamMatchmaking;
using Members=Il2CppSystem.Collections.Generic.List<PotatoPeeler.Net.CoopMember>;

[BepInPlugin("local.potatoplease.shiftfour","Shift Four","0.2.4")]
[BepInProcess("PotatoPlease.exe")]
public sealed class ShiftFour : BasePlugin {
    const string Key="local.potatoplease.shiftfour";
    static ManualLogSource log;
    static bool enabled, uiOk=true;
    static long refreshAt;
    static int lastKeyFrame=-1;
    static long inviteAt;
    static bool seen;

    public override void Load(){
        log=Log;
        var h=new Harmony(Key);
        try {
            if (BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.ContainsKey("local.potatoplease.four")){
                log.LogError("Remove PotatoFour.dll before using Shift Four.");return;
            }
            if (CoopSession.MaxPlayers!=2) {log.LogWarning("Unknown base capacity, disabled.");return;}
            TestRoster();
            void Hook(Type t,string name,string callback,bool before=false) {
                var m=AccessTools.Method(t,name)??throw new MissingMethodException(name);
                var hook=new HarmonyMethod(typeof(ShiftFour),callback);
                if(before) h.Patch(m,prefix:hook);else h.Patch(m,postfix:hook);
            }
            Hook(typeof(CoopSession),"PotatoPeeler_Net_ICoopTransportSink_OnPeerJoined",nameof(Join),true);
            Hook(typeof(CoopSession),"SetRoster",nameof(Report));
            Hook(typeof(CoopSession),"Update",nameof(Tick));
            Hook(typeof(CoopPlayers),"Start",nameof(WorldReady));
            Hook(typeof(CoopPlayers),"OnPose",nameof(Pose));
            Hook(typeof(CoopLobbyStrip),"Update",nameof(Menu));
            Hook(typeof(SteamTransport),"OnLobbyCreated",nameof(Open));
            Hook(typeof(SteamTransport),"OnLobbyEnter",nameof(Open));
            enabled=true;
            log.LogInfo("Shift Four active. In host menu F8 opens Steam invitations.");
        }catch(Exception e){enabled=false;log.LogError(e);}
    }

    static void Append(Members list,CoopMember member) {
        int n=list.Count;
        if(list.System_Collections_IList_Add(member)!=n || list.Count!=n+1 ||
           list[n].Id!=member.Id || list[n].Slot!=member.Slot || list[n].Name!=member.Name || list[n].Tag!=member.Tag)
            throw new InvalidOperationException("Roster roundtrip failed.");
    }
    static void TestRoster() {
        log.LogInfo("Starting offline roster test");
        var fixture=new Members();
        for(byte i=0;i<4;i++)Append(fixture,new CoopMember((ulong)(10+i),i,(byte)(10+i),"Тест "+i));
        var copy=new Members();
        for(int i=0;i<4;i++)Append(copy,fixture[i]);
        for(int i=0;i<4;i++)if(copy[i].Id!=(ulong)(10+i)||copy[i].Name!="Тест "+i)
            throw new InvalidOperationException("Invalid test roster");
        log.LogInfo("Offline test OK: constructed and copied 4 members.");
    }
    static void Open(SteamTransport __instance) {
        if(!enabled)return;
        try {
            var lobby=__instance._lobby;
            if(lobby.m_SteamID==0 || !Seats.Owner(SteamUser.GetSteamID().m_SteamID,SM.GetLobbyOwner(lobby).m_SteamID))return;
            if(Seats.CanExpand(SM.GetLobbyMemberLimit(lobby),CoopSession.MaxPlayers))
                SM.SetLobbyMemberLimit(lobby,Seats.Limit);
            log.LogInfo("Host Steam limit "+SM.GetLobbyMemberLimit(lobby));
        }catch(Exception e){log.LogWarning(e);}
    }

    static void Report(CoopSession __instance) {
        if(!enabled)return;
        try{
            var s=__instance;
            var count=s._roster.Count;
            if(count==0 || !CoopSession.OnSteam || s._steam==null)return;
            var l=s._steam._lobby;
            if(l.m_SteamID==0)return;
            if(CoopSession.IsHost && count>=3) refresh.Start(l.m_SteamID,Environment.TickCount64);
            else refresh.Clear();
            log.LogInfo($"Steam members {SM.GetNumLobbyMembers(l)}, game roster {count}, links {s._peers.Count}");
        }catch(Exception e){log.LogWarning(e);}
    }

    // Only the Steam host handles extra seats. Normal joins, departures and all guests use the game code.
    static bool Join(CoopSession __instance, ICoopTransport __0, ulong __1) {
        if(!enabled)return true;
        var s=__instance;
        ulong peer=__1;
        bool added=false;
        try {
            if(!CoopSession.OnSteam || !CoopSession.IsHost || s._leaving || s._roster.Count<2 ||
               s._roster.Count>=Seats.Limit || s._steam==null || s._active==null || __0==null ||
               __0.Pointer!=s._active.Pointer || __0.Pointer!=s._steam.Pointer ||
               !s._steam.IsHost || s._peers.Contains(peer) || s.IsMember(peer) || s.IsKicked(peer))return true;
            var l=s._steam._lobby;
            if(l.m_SteamID==0 || SM.GetLobbyMemberLimit(l)!=Seats.Limit)return true;
            var owner=SM.GetLobbyOwner(l).m_SteamID;
            int n=SM.GetNumLobbyMembers(l);
            if(n<3 || n>Seats.Limit || owner!=SteamUser.GetSteamID().m_SteamID)return true;
            var steam=new ulong[n];
            for(int i=0;i<n;i++)steam[i]=SM.GetLobbyMemberByIndex(l,i).m_SteamID;
            var current=s._roster;
            var ids=new ulong[current.Count];
            var slots=new byte[ids.Length];
            for(int i=0;i<ids.Length;i++){ids[i]=current[i].Id;slots[i]=current[i].Slot;}
            int slot=Seats.Extra(owner,s.LocalId,peer,s.IsKicked(peer),steam,ids,slots);
            log.LogInfo($"Steam members {n}, game before {ids.Length}, proposed slot {slot}");
            if(slot<0)return true;
            var next=new Members();
            for(int i=0;i<ids.Length;i++)Append(next,current[i]);
            log.LogInfo("Existing roster copied.");
            Append(next,new CoopMember(peer,(byte)slot,s.NextTag(),s._steam.NameOf(peer)));
            log.LogInfo("New roster prepared.");
            s._peers.Add(peer);
            added=true;
            s._lastHeard[peer]=UnityEngine.Time.realtimeSinceStartup;
            log.LogInfo("Applying game roster.");
            s.SetRoster(next);
            if(!s.IsMember(peer) || s._roster.Count!=ids.Length+1)
                throw new InvalidOperationException("Game did not retain the extra slot.");
            log.LogInfo("Sharing roster.");
            s.SendRoster();
            log.LogInfo("Notifying listeners.");
            s.PeerJoined?.Invoke(peer);
            log.LogInfo($"Extra slot registered. Game roster {s._roster.Count}. Check guest sync.");
            return false;
        }catch(Exception e){
            log.LogError(e);
            if(!added)return true;
            try {
                if(!s.IsMember(peer)){
                    s._peers.Remove(peer);
                    s._lastHeard.Remove(peer);
                    return true;
                }
            }catch(Exception err){log.LogError(err);}
            return false;
        }
    }

    static readonly Refresh refresh = new Refresh();
    static bool syncOk=true;
    static long diagnosticAt;
    static int poseMask;
    static void WorldReady() {
        poseMask=0;
        startSpace.Begin(Environment.TickCount64);
        if(!enabled || !syncOk)return;
        try {
            var s=CoopSession.Instance;
            if(s==null || !CoopSession.OnSteam || s._steam==null)return;
            log.LogInfo($"Scene loaded. Game roster {s._roster.Count}, host {CoopSession.IsHost}.");
            if(CoopSession.IsHost && s._roster.Count>=3)
                refresh.Start(s._steam._lobby.m_SteamID,Environment.TickCount64);
        }catch(Exception e){log.LogWarning(e);}
    }
    static void Tick(CoopSession __instance) {
        if(!enabled || !syncOk)return;
        try {
            var s=__instance;
            if(!CoopSession.OnSteam || !CoopSession.IsHost || s._leaving || s._steam==null) {
                refresh.Clear();return;
            }
            int n=s._roster.Count;
            if(n<3||n>4) {refresh.Clear();return;}
            var l=s._steam._lobby;
            long now=Environment.TickCount64;
            bool key=UnityEngine.Application.isFocused && Keyboard.current!=null && Keyboard.current.f9Key.wasPressedThisFrame;
            if(!refresh.Take(l.m_SteamID,now,key))return;
            if(SM.GetLobbyOwner(l).m_SteamID!=s.LocalId || !s._steam.IsHost ||
               SM.GetNumLobbyMembers(l)!=n || s._peers.Count!=n-1)return;
            for(int i=0;i<n;i++){
                ulong id=SM.GetLobbyMemberByIndex(l,i).m_SteamID;
                if(id==0 || !s.IsMember(id) || (id!=s.LocalId && (!s._peers.Contains(id)||s.IsKicked(id))))return;
            }
            s.SendRoster();
            log.LogInfo($"Roster refresh ({(key?"F9":"scheduled")}), members {n}");
        }catch(Exception e){syncOk=false;log.LogWarning(e);}
    }
    // Count distinct slots with position updates. Do not retain player names, Steam IDs or coordinates.
    static readonly SpawnWindow startSpace=new SpawnWindow();
    static void CheckStart(CoopPlayers group,ulong peer) {
        long now=Environment.TickCount64;
        if(!startSpace.Active(now))return;
        try{
            var s=group._session;
            if(s==null || !CoopSession.IsGuest || !CoopSession.OnSteam || s._roster.Count<3)return;
            var local=group._bound;
            if(local==null || !local.IsLocal || local.Move==null)return;
            var move=local.Move;
            if(move.IsMoving || move.CurrentSpeed>0.12f){startSpace.Reset();return;}
            if(CoopStartGate.Holding || !local.ControlsEnabled || move.Suspended)return;
            var remote=group.Find(peer);
            if(remote==null || !remote._hasPose)return;
            var diff=local.Position-remote._targetPosition;
            int slot=s.SlotOf(s.LocalId);
            var controller=move._controller;
            if(controller==null || !controller.enabled || !controller.detectCollisions || !controller.isGrounded)return;
            if(!startSpace.Try(now,s._roster.Count,slot,s.SlotOf(peer),false,move.IsGrounded,diff.x,diff.y,diff.z))return;
            var body=controller.bounds;
            var pos=body.center;
            var up=UnityEngine.Vector3.up;
            var right=controller.transform.right;
            right.y=0f;
            if(right.sqrMagnitude<0.7f)return;
            right=right.normalized;
            float radius=Math.Max(body.extents.x,body.extents.z);
            if(radius<0.1f || radius>0.47f || body.extents.y<=radius)return;
            const int mask=-5;
            const UnityEngine.QueryTriggerInteraction ignore=UnityEngine.QueryTriggerInteraction.Ignore;
            foreach(var sign in new int[]{slot==2?1:-1,slot==2?-1:1}){
                var delta=right*(sign*Math.Max(0.84f,2*radius+0.12f));
                var target=pos+delta;
                UnityEngine.RaycastHit floor;
                var bottom=target-up*body.extents.y;
                if(!UnityEngine.Physics.Raycast(bottom+up*0.25f,-up,out floor,0.43f,mask,ignore) ||
                    floor.normal.y<0.9f || Math.Abs(floor.point.y-bottom.y)>0.12f)continue;
                var h=up*Math.Max(0,body.extents.y-radius-0.045f);
                if(UnityEngine.Physics.CheckCapsule(target-h,target+h,radius+0.015f,mask,ignore))continue;
                bool clear=true;
                for(int i=0;i<s._roster.Count;i++){
                    var id=s._roster[i].Id;
                    if(id==s.LocalId)continue;
                    var other=group.Find(id);
                    if(other==null || !other._hasPose)continue;
                    var gap=local.Position+delta-other._targetPosition;
                    if(gap.x*gap.x+gap.z*gap.z<0.49f){clear=false;break;}
                }
                if(!clear)continue;
                controller.Move(delta);
                log.LogInfo("Spawn overlap: one side step attempted.");
                return;
            }
            log.LogInfo("Spawn overlap: no free ground found.");
        }catch(Exception e){startSpace.Reset();log.LogWarning(e);}
    }
    static void Pose(CoopPlayers __instance,ulong __0){
        if(!enabled || !syncOk)return;
        CheckStart(__instance,__0);
        if(Environment.TickCount64<diagnosticAt)return;
        try{
            var s=__instance._session;
            if(s==null || !CoopSession.OnSteam)return;
            int slot=s.SlotOf(__0);
            int bit=slot>=0&&slot<4?1<<slot:16;
            long now=Environment.TickCount64;
            if((poseMask&bit)!=0){diagnosticAt=now+35;return;}
            poseMask|=bit;
            log.LogInfo($"Pose received, slot {slot}, roster {s._roster.Count}, remote objects {__instance._remotes.Count}");
        }catch(Exception e){diagnosticAt=long.MaxValue;log.LogWarning(e);}
    }

    static void Menu(CoopLobbyStrip __instance){
        if(!enabled || !uiOk)return;
        try {
            var s=__instance._bound ?? CoopSession.Instance;
            if(s==null || CoopSession.IsGuest)return;
            if(!seen){seen=true;log.LogInfo("Lobby panel ready.");}
            bool key=Keyboard.current!=null && Keyboard.current.f8Key.wasPressedThisFrame &&
                     UnityEngine.Time.frameCount!=lastKeyFrame && Environment.TickCount64>=inviteAt;
            if(key) {
                lastKeyFrame=UnityEngine.Time.frameCount;
                inviteAt=Environment.TickCount64+1100;
                log.LogInfo("F8 in lobby panel.");
            }
            if(!CoopSession.OnSteam || !CoopSession.IsHost || s._steam==null || s._steam._lobby.m_SteamID==0){
                if(key && !CoopSession.InLobby && s.CanInvite) {
                    log.LogInfo("Requesting lobby and invite dialog.");
                    s.HostOnSteam();
                }
                return;
            }
            var l=s._steam._lobby;
            if(!key && Environment.TickCount64<refreshAt)return;
            refreshAt=Environment.TickCount64+250;
            if(SM.GetLobbyMemberLimit(l)!=Seats.Limit || SM.GetLobbyOwner(l).m_SteamID!=s.LocalId)return;
            int count=SM.GetNumLobbyMembers(l);
            if(key && count<Seats.Limit){
                SteamFriends.ActivateGameOverlayInviteDialog(l);
                log.LogInfo("Steam invite dialog requested.");
            }
            var caption=__instance.caption;
            string label="STEAM "+count+"  ИГРА "+s._roster.Count+"/4"+(count<4?"  F8+":"");
            if(caption!=null && caption.text!=label)caption.text=label;
        }catch(Exception e){uiOk=false;log.LogWarning(e);}
    }
}
