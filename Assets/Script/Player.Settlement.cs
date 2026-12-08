using Mirror;

/// <summary>客户端确认副本结算；服务器等全部在线玩家确认后统一回主城。</summary>
public sealed partial class Player
{
    public void ConfirmDungeonSettlement()
    {
        if (!isLocalPlayer) return;
        CmdConfirmDungeonSettlement();
    }

    [Command]
    private void CmdConfirmDungeonSettlement()
    {
        if (!NetworkServer.active) return;
        DungeonSettlementServer.Confirm(this);
    }
}
