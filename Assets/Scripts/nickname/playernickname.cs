using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class PlayerNickname : NetworkBehaviour
{
    [Header("3D Текст над головой")]
    public TMP_Text overheadText;

    [Header("Что скрывать, пока игрок не ввёл ник")]
    public GameObject playerVisualsAndCamera;

    // Ссылка на камеру нашего локального игрока, чтобы ники всех других игроков смотрели в неё
    public static Camera LocalPlayerCamera { get; private set; }

    private readonly SyncVar<string> _playerName = new SyncVar<string>();
    private static readonly HashSet<string> _takenNicknames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    public string CurrentNickname => _playerName.Value;


    private void Awake()
    {
        _playerName.OnChange += OnNicknameChanged;
    }

    private void OnDestroy()
    {
        _playerName.OnChange -= OnNicknameChanged;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (overheadText != null)
            overheadText.text = _playerName.Value;

        if (base.IsOwner)
        {
            // Запоминаем камеру нашего игрока
            LocalPlayerCamera = GetComponentInChildren<Camera>(true);

            if (overheadText != null)
                overheadText.gameObject.SetActive(false);

            if (NicknameUIManager.Instance != null)
            {
                NicknameUIManager.Instance.OnNicknameSubmitted += HandleNicknameSubmitted;

                string savedNick = NicknameUIManager.Instance.GetSavedNickname();
                if (!string.IsNullOrEmpty(savedNick))
                {
                    ServerRequestNickname(savedNick);
                }
                else
                {
                    // Обязательный ввод при первом входе (кнопка "Отмена" скрыта)
                    NicknameUIManager.Instance.ShowMandatoryPanel("Введите ваш никнейм:");
                }
            }
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (base.IsOwner && NicknameUIManager.Instance != null)
            NicknameUIManager.Instance.OnNicknameSubmitted -= HandleNicknameSubmitted;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        if (!string.IsNullOrEmpty(_playerName.Value))
            _takenNicknames.Remove(_playerName.Value);
    }

    private void HandleNicknameSubmitted(string newNick)
    {
        if (base.IsOwner)
            ServerRequestNickname(newNick);
    }

    [ServerRpc]
    private void ServerRequestNickname(string requestedNick)
    {
        if (string.IsNullOrWhiteSpace(requestedNick))
        {
            TargetNicknameRejected(base.Owner, "Никнейм не может быть пустым!");
            return;
        }

        requestedNick = requestedNick.Trim();
        if (requestedNick.Length > 16)
            requestedNick = requestedNick.Substring(0, 16);

        if (_takenNicknames.Contains(requestedNick) && !string.Equals(_playerName.Value, requestedNick, System.StringComparison.OrdinalIgnoreCase))
        {
            TargetNicknameRejected(base.Owner, $"Ник «{requestedNick}» уже занят! Выберите другой.");
            return;
        }

        if (!string.IsNullOrEmpty(_playerName.Value))
            _takenNicknames.Remove(_playerName.Value);

        _takenNicknames.Add(requestedNick);
        _playerName.Value = requestedNick;

        TargetNicknameAccepted(base.Owner);
    }

    [TargetRpc]
    private void TargetNicknameRejected(NetworkConnection conn, string reason)
    {
        if (NicknameUIManager.Instance != null)
        {
            // Обязательный ввод при дубликате ника (кнопка "Отмена" скрыта)
            NicknameUIManager.Instance.ShowMandatoryPanel(reason);
        }
    }

    [TargetRpc]
    private void TargetNicknameAccepted(NetworkConnection conn)
    {
        if (NicknameUIManager.Instance != null)
        {
            NicknameUIManager.Instance.HidePanel();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnNicknameChanged(string prev, string next, bool asServer)
    {
        if (overheadText != null)
            overheadText.text = next;
    }

    private void LateUpdate()
    {
        if (overheadText == null || !overheadText.gameObject.activeInHierarchy) return;

        Camera targetCam = LocalPlayerCamera != null ? LocalPlayerCamera : Camera.main;

        if (targetCam != null)
        {
            overheadText.transform.rotation = targetCam.transform.rotation;
        }
    }

}
