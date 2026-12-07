using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NicknameUIManager : MonoBehaviour
{
    public static NicknameUIManager Instance { get; private set; }

    [Header("UI Элементы панели ввода")]
    public GameObject nicknamePanel;
    public TMP_InputField nicknameInput;
    public TMP_Text errorText;
    public Button confirmButton;
    public Button cancelButton;

    [Header("Настройки")]
    public int minLength = 2;
    public int maxLength = 16;

    private const string PREF_KEY = "PlayerNickname";
    private bool _canCancel = false;

    public System.Action<string> OnNicknameSubmitted;

    public static bool IsNicknamePanelOpen => Instance != null && Instance.nicknamePanel != null && Instance.nicknamePanel.activeSelf;

    private void Awake()
    {
        Instance = this;

        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnConfirmClicked);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnCancelClicked);

        if (nicknamePanel != null)
            nicknamePanel.SetActive(false);
    }

    private void Update()
    {
        // Открываем меню по M только если оно сейчас закрыто!
        if (!IsNicknamePanelOpen && Input.GetKeyDown(KeyCode.M))
        {
            OpenChangeNicknameMenu();
        }
    }

    public void OpenChangeNicknameMenu()
    {
        // Защита от повторного открытия, пока игрок уже вводит ник
        if (IsNicknamePanelOpen) return;

        _canCancel = true;
        ShowPanel("введи новый никнейм:");
    }

    public string GetSavedNickname()
    {
        return PlayerPrefs.GetString(PREF_KEY, "").Trim();
    }

    public void SaveNickname(string nick)
    {
        PlayerPrefs.SetString(PREF_KEY, nick.Trim());
        PlayerPrefs.Save();
    }

    public void ShowMandatoryPanel(string errorMessage)
    {
        _canCancel = false;
        ShowPanel(errorMessage);
    }

    public void ShowPanel(string errorMessage)
    {
        nicknamePanel.SetActive(true);
        errorText.text = errorMessage;
        nicknameInput.text = GetSavedNickname();

        if (cancelButton != null)
            cancelButton.gameObject.SetActive(_canCancel);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        nicknameInput.ActivateInputField();
    }

    public void HidePanel()
    {
        nicknamePanel.SetActive(false);
    }

    private void OnCancelClicked()
    {
        if (!_canCancel) return;

        HidePanel();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnConfirmClicked()
    {
        string nick = nicknameInput.text.Trim();

        if (nick.Length < minLength)
        {
            errorText.text = $"ник не может быть короче {minLength} символов";
            return;
        }

        if (nick.Length > maxLength)
            nick = nick.Substring(0, maxLength);

        errorText.text = "";
        SaveNickname(nick);
        HidePanel();

        OnNicknameSubmitted?.Invoke(nick);
    }
}
