using FishNet.Connection;
using FishNet.Object;
using System.Collections.Generic;
using UnityEngine;

public class AuthSpawner : NetworkBehaviour
{
    [Header("Настройки спавна")]
    public NetworkObject playerPrefab;
    public Transform[] spawnPoints;

    // Список занятых ников на сервере (привязан к подключению клиента)
    private static readonly Dictionary<NetworkConnection, string> _authorizedPlayers = new Dictionary<NetworkConnection, string>();
    private static readonly HashSet<string> _takenNicknames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

    public override void OnStartClient()
    {
        base.OnStartClient();
        Debug.Log("AuthSpawner: клиент подключился и запустился!");

        // Подписываемся на кнопку ввода ника
        if (NicknameUIManager.Instance != null)
        {
            NicknameUIManager.Instance.OnNicknameSubmitted += HandleNicknameSubmitted;

            string savedNick = NicknameUIManager.Instance.GetSavedNickname();
            if (!string.IsNullOrEmpty(savedNick))
            {
                // Ник есть в сохранениях — сразу шлём запрос на авторизацию и спавн
                ServerAuthorizeAndSpawn(savedNick);
            }
            else
            {
                // Ника нет — показываем окно ввода, игрок пока НЕ заспавнен
                NicknameUIManager.Instance.ShowPanel("Введите никнейм для входа:");
            }
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (NicknameUIManager.Instance != null)
            NicknameUIManager.Instance.OnNicknameSubmitted -= HandleNicknameSubmitted;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        // Подписываемся на выход клиентов, чтобы освобождать их ники
        base.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        base.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        _authorizedPlayers.Clear();
        _takenNicknames.Clear();
    }

    private void OnRemoteConnectionState(NetworkConnection conn, FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == FishNet.Transporting.RemoteConnectionState.Stopped)
        {
            if (_authorizedPlayers.TryGetValue(conn, out string nick))
            {
                _takenNicknames.Remove(nick);
                _authorizedPlayers.Remove(conn);
            }
        }
    }

    private void HandleNicknameSubmitted(string nick)
    {
        ServerAuthorizeAndSpawn(nick);
    }

    // 1. Клиент просит сервер проверить ник и заспавнить персонажа
    [ServerRpc(RequireOwnership = false)]
    private void ServerAuthorizeAndSpawn(string requestedNick, NetworkConnection sender = null)
    {
        if (sender == null) return;

        // Защита: если этот клиент уже заспавнен, не спавним второй раз
        if (_authorizedPlayers.ContainsKey(sender)) return;

        if (string.IsNullOrWhiteSpace(requestedNick))
        {
            TargetAuthFailed(sender, "Никнейм не может быть пустым!");
            return;
        }

        requestedNick = requestedNick.Trim();
        if (requestedNick.Length > 16)
            requestedNick = requestedNick.Substring(0, 16);

        // Проверяем, не занят ли ник
        if (_takenNicknames.Contains(requestedNick))
        {
            TargetAuthFailed(sender, $"Ник «{requestedNick}» уже занят! Введите другой.");
            return;
        }

        // Регистрируем ник за этим подключением
        _takenNicknames.Add(requestedNick);
        _authorizedPlayers[sender] = requestedNick;

        // Выбираем точку спавна
        Vector3 spawnPos = Vector3.up;
        Quaternion spawnRot = Quaternion.identity;
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
            spawnPos = point.position;
            spawnRot = point.rotation;
        }

        // Создаём и спавним игрока, передавая ему владение (sender)
        NetworkObject playerInstance = Instantiate(playerPrefab, spawnPos, spawnRot);
        base.ServerManager.Spawn(playerInstance, sender);

        // Сразу записываем утверждённый ник в скрипт игрока
        if (playerInstance.TryGetComponent(out PlayerNickname playerNickname))
        {
            //playerNickname.SetApprovedNickname(requestedNick);
        }

        TargetAuthSuccess(sender);
    }

    [TargetRpc]
    private void TargetAuthFailed(NetworkConnection conn, string reason)
    {
        if (NicknameUIManager.Instance != null)
            NicknameUIManager.Instance.ShowPanel(reason);
    }

    [TargetRpc]
    private void TargetAuthSuccess(NetworkConnection conn)
    {
        if (NicknameUIManager.Instance != null)
        {
            NicknameUIManager.Instance.HidePanel();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
