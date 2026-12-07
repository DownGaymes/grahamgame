using FishNet.Connection;
using FishNet.Object;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NetworkChat : NetworkBehaviour
{
    [Header("UI Элементы")]
    public TMP_InputField chatInput;
    public TMP_Text chatHistoryText;
    public ScrollRect scrollRect;

    [Header("Настройки")]
    public int maxMessages = 50;
    public int maxMessageLength = 150;
    public KeyCode openChatKey = KeyCode.T;
    public KeyCode sendChatKey = KeyCode.Return;
    public KeyCode closeChatKey = KeyCode.Escape;

    private readonly List<string> _messages = new List<string>();
    public static bool IsChatTyping { get; private set; }

    private void Update()
    {
        if (!IsSpawned || chatInput == null) return;

        IsChatTyping = chatInput.isFocused;

        // 1. Открываем чат по T, если сейчас не печатаем
        if (!chatInput.isFocused && Input.GetKeyDown(openChatKey))
        {
            StartCoroutine(OpenChatRoutine());
            return;
        }

        // 2. Если чат уже открыт — проверяем отправку (Enter) или отмену (Esc)
        if (chatInput.isFocused)
        {
            if (Input.GetKeyDown(sendChatKey))
            {
                SendChatMessage();
            }
            else if (Input.GetKeyDown(closeChatKey))
            {
                CloseChat();
            }
        }
    }

    private IEnumerator OpenChatRoutine()
    {
        chatInput.ActivateInputField();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Ждём конец кадра и стираем случайно вписанную букву 't' или 'е'
        yield return null;
        chatInput.text = "";
    }

    private void CloseChat()
    {
        chatInput.text = "";
        chatInput.DeactivateInputField();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void SendChatMessage()
    {
        if (chatInput == null) return;

        string text = chatInput.text.Trim();
        CloseChat();

        if (string.IsNullOrEmpty(text)) return;

        if (text.Length > maxMessageLength)
            text = text.Substring(0, maxMessageLength);

        ServerSendMessage(text);
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerSendMessage(string rawMessage, NetworkConnection sender = null)
    {
        if (string.IsNullOrWhiteSpace(rawMessage)) return;
        rawMessage = rawMessage.Trim();
        if (rawMessage.Length > maxMessageLength)
            rawMessage = rawMessage.Substring(0, maxMessageLength);

        string senderName = sender != null ? $"Игрок #{sender.ClientId}" : "Сервер";
        string formattedMessage = $"<b>[{senderName}]:</b> {rawMessage}";

        ObserversReceiveMessage(formattedMessage);
    }

    [ObserversRpc]
    private void ObserversReceiveMessage(string message)
    {
        _messages.Add(message);
        if (_messages.Count > maxMessages)
            _messages.RemoveAt(0);

        if (chatHistoryText != null)
        {
            chatHistoryText.text = string.Join("\n", _messages);
        }

        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}
