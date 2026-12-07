using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class ChairSeat : NetworkBehaviour
{
    [Header("Настройки места")]
    [Tooltip("Название места для списка хоста (например: Зелёное кресло, Стул 1)")]
    public string seatName = "Стул";

    [Tooltip("Точка на стуле, куда телепортируется игрок при посадке")]
    public Transform sitPoint;

    [Tooltip("Точка рядом со стулом, куда телепортируется игрок при вставании")]
    public Transform standPoint;

    public readonly SyncVar<bool> IsOccupied = new SyncVar<bool>(false);
    public readonly SyncVar<string> OccupantName = new SyncVar<string>("");

    private NetworkConnection _occupant;
    public NetworkConnection Occupant => _occupant;
    public Transform handPoint;

    public override void OnStartServer()
    {
        base.OnStartServer();
        base.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        base.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
    }

    private void OnRemoteConnectionState(NetworkConnection conn, FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == FishNet.Transporting.RemoteConnectionState.Stopped && _occupant == conn)
        {
            ClearSeat();
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void ServerTryOccupy(NetworkConnection sender = null)
    {
        if (sender == null) return;

        // Не пускаем никого за стол, если партия уже идёт!
        if (DurakGameManager.Instance != null && DurakGameManager.Instance.IsGameActive.Value)
        {
            TargetOccupyResult(sender, false);
            return;
        }


        if (IsOccupied.Value)
        {
            TargetOccupyResult(sender, false);
            return;
        }

        IsOccupied.Value = true;
        _occupant = sender;
        OccupantName.Value = GetPlayerNickname(sender);

        TargetOccupyResult(sender, true);
    }

    [ServerRpc(RequireOwnership = false)]
    public void ServerVacate(NetworkConnection sender = null)
    {
        if (sender != null && _occupant == sender)
        {
            ClearSeat();
        }
    }

    private void ClearSeat()
    {
        _occupant = null;
        IsOccupied.Value = false;
        OccupantName.Value = "";
    }

    // Достаём никнейм игрока из его заспавненного персонажа на сервере
    private string GetPlayerNickname(NetworkConnection conn)
    {
        if (conn != null && conn.FirstObject != null)
        {
            if (conn.FirstObject.TryGetComponent(out PlayerNickname nickComp) && !string.IsNullOrEmpty(nickComp.CurrentNickname))
            {
                return nickComp.CurrentNickname;
            }
        }
        return $"Игрок #{conn.ClientId}";
    }

    [TargetRpc]
    private void TargetOccupyResult(NetworkConnection conn, bool approved)
    {
        if (approved && PlayerChairSit.LocalPlayer != null)
        {
            PlayerChairSit.LocalPlayer.ConfirmSitDown(this);
        }
        else if (!approved && PlayerChairSit.LocalPlayer != null)
        {
            PlayerChairSit.LocalPlayer.CancelWaitingApproval();
        }
    }
}
