using Mirror;

/// <summary>客户端 → 服务器的组队请求。</summary>
public sealed partial class Player
{
    public void SendPartyInvite(int targetId)
    {
        if (!isLocalPlayer) return;
        CmdPartyInvite(targetId);
    }

    [Command]
    private void CmdPartyInvite(int targetId)
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.Invite(this, targetId);
    }

    public void AcceptPartyInvite(int fromId)
    {
        if (!isLocalPlayer) return;
        CmdPartyAccept(fromId);
    }

    [Command]
    private void CmdPartyAccept(int fromId)
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.Accept(this, fromId);
    }

    public void RejectPartyInvite(int fromId)
    {
        if (!isLocalPlayer) return;
        CmdPartyReject(fromId);
    }

    [Command]
    private void CmdPartyReject(int fromId)
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.Reject(this, fromId);
    }

    public void LeaveParty()
    {
        if (!isLocalPlayer) return;
        CmdPartyLeave();
    }

    [Command]
    private void CmdPartyLeave()
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.Leave(this);
    }

    public void KickPartyMember(int targetId)
    {
        if (!isLocalPlayer) return;
        CmdPartyKick(targetId);
    }

    [Command]
    private void CmdPartyKick(int targetId)
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.Kick(this, targetId);
    }

    public void SendPartyReady(bool ready)
    {
        if (!isLocalPlayer) return;
        CmdPartyReady(ready);
    }

    [Command]
    private void CmdPartyReady(bool ready)
    {
        if (!NetworkServer.active) return;
        SocialPartyServer.SetReady(this, ready);
    }
}
