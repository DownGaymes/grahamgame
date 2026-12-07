using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DurakGameManager : NetworkBehaviour
{
    public static DurakGameManager Instance { get; private set; }

    [Header("Стулья за столом")]
    public ChairSeat hostChair;
    public ChairSeat[] otherChairs;

    [Header("UI Меню хоста (в зелёном кресле)")]
    public GameObject hostMenuPanel;
    public TMP_Text seatedPlayersText;
    public TMP_Text deckSizeText;
    public Button switchDeckButton;
    public Button startGameButton;

    [Header("UI Игрового процесса (HUD за столом)")]
    public GameObject gameHudPanel;
    public TMP_Text gameStatusText;
    public Button passBitoButton;
    public Button takeCardsButton;
    [Header("Баннер конца игры")]
    public GameObject gameOverPanel;
    public TMP_Text gameOverText;
    public float postGameDelay = 5f; // Сколько секунд висит баннер перед очисткой стола

    private bool _isShowingGameOverBanner = false;


    public readonly SyncVar<int> DeckSize = new SyncVar<int>(36);
    public readonly SyncVar<bool> IsGameActive = new SyncVar<bool>(false);
    public readonly SyncVar<DurakCard> TrumpCard = new SyncVar<DurakCard>();
    public readonly SyncVar<int> DeckRemainingCount = new SyncVar<int>(0);
    public readonly SyncVar<int> CurrentAttackerClientId = new SyncVar<int>(-1);
    public readonly SyncVar<int> CurrentDefenderClientId = new SyncVar<int>(-1);
    public readonly SyncVar<bool> IsDefenderTaking = new SyncVar<bool>(false);
    public readonly SyncVar<bool> FirstBitoHappened = new SyncVar<bool>(false);

    public readonly SyncList<TablePair> TablePairs = new SyncList<TablePair>();
    public readonly SyncDictionary<int, int> SeatCardCounts = new SyncDictionary<int, int>();

    private readonly List<DurakCard> _serverDeck = new List<DurakCard>();
    private readonly Dictionary<NetworkConnection, List<DurakCard>> _serverHands = new Dictionary<NetworkConnection, List<DurakCard>>();
    private readonly List<NetworkConnection> _activePlayers = new List<NetworkConnection>();
    private readonly Dictionary<NetworkConnection, int> _playerSeatMap = new Dictionary<NetworkConnection, int>();
    private readonly HashSet<NetworkConnection> _passedPlayers = new HashSet<NetworkConnection>();
    private int _defenderInitialHandCount = 6;

    public List<DurakCard> LocalHand { get; private set; } = new List<DurakCard>();
    public System.Action OnTableVisualsDirty;

    private void Awake()
    {
        Instance = this;

        if (hostMenuPanel != null) hostMenuPanel.SetActive(false);
        if (gameHudPanel != null) gameHudPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (switchDeckButton != null) switchDeckButton.onClick.AddListener(() => ServerToggleDeckSize());
        if (startGameButton != null) startGameButton.onClick.AddListener(() => ServerStartGame());
        if (passBitoButton != null) passBitoButton.onClick.AddListener(() => ServerPressBito());
        if (takeCardsButton != null) takeCardsButton.onClick.AddListener(() => ServerPressTake());

        DeckSize.OnChange += (_, __, ___) => UpdateHostUI();
        TablePairs.OnChange += (_, __, ___, ____, _____) => OnTableVisualsDirty?.Invoke();
        SeatCardCounts.OnChange += (_, __, ___, ____) => OnTableVisualsDirty?.Invoke();
    }
    public override void OnStartServer()
    {
        base.OnStartServer();
        base.ServerManager.OnRemoteConnectionState += OnPlayerDisconnectedServer;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        base.ServerManager.OnRemoteConnectionState -= OnPlayerDisconnectedServer;
    }

    private void OnPlayerDisconnectedServer(NetworkConnection conn, FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != FishNet.Transporting.RemoteConnectionState.Stopped) return;

        // Проверяем, участвовал ли вышедший игрок в текущей партии
        if (IsGameActive.Value && _serverHands.ContainsKey(conn))
        {
            string leftPlayerName = $"Игрок #{conn.ClientId}";
            if (conn.FirstObject != null && conn.FirstObject.TryGetComponent(out PlayerNickname nick) && !string.IsNullOrEmpty(nick.CurrentNickname))
            {
                leftPlayerName = nick.CurrentNickname;
            }

            StartCoroutine(ServerAbortMatchRoutine($"Игра прервана:\n<color=#facc15>{leftPlayerName}</color> вышел из игры"));
        }
    }

    private void Update()
    {
        if (!IsSpawned) return;

        bool amISittingInHostChair = !IsGameActive.Value
            && !_isShowingGameOverBanner
            && PlayerChairSit.LocalPlayer != null
            && PlayerChairSit.LocalPlayer.IsSittingOn(hostChair);
        bool amISitting = PlayerChairSit.LocalPlayer != null && PlayerChairSit.LocalPlayer.IsSitting;

        if (hostMenuPanel != null && hostMenuPanel.activeSelf != amISittingInHostChair)
        {
            hostMenuPanel.SetActive(amISittingInHostChair);
            if (amISittingInHostChair)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                UpdateHostUI();
            }
            else if (!NicknameUIManager.IsNicknamePanelOpen && !IsGameActive.Value)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        if (amISittingInHostChair)
            UpdateHostUI();

        bool showGameHud = IsGameActive.Value && amISitting;
        if (gameHudPanel != null && gameHudPanel.activeSelf != showGameHud)
            gameHudPanel.SetActive(showGameHud);

        if (showGameHud)
            UpdateGameHud();
    }

    private void UpdateHostUI()
    {
        int seated = 0;
        if (hostChair != null && hostChair.IsOccupied.Value) seated++;
        if (otherChairs != null)
            foreach (var c in otherChairs)
                if (c != null && c.IsOccupied.Value) seated++;

        if (seatedPlayersText != null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            if (hostChair != null)
            {
                string occ = hostChair.IsOccupied.Value ? $"<color=#4ade80>{hostChair.OccupantName.Value}</color>" : "<color=#71717a>пусто</color>";
                sb.AppendLine($"<b>{hostChair.seatName}:</b> {occ}");
            }
            if (otherChairs != null)
            {
                foreach (var chair in otherChairs)
                {
                    if (chair == null) continue;
                    string occ = chair.IsOccupied.Value ? $"<color=#60a5fa>{chair.OccupantName.Value}</color>" : "<color=#71717a>пусто</color>";
                    sb.AppendLine($"<b>{chair.seatName}:</b> {occ}");
                }
            }
            seatedPlayersText.text = sb.ToString();
        }

        if (deckSizeText != null) deckSizeText.text = $"{DeckSize.Value}";
        if (startGameButton != null) startGameButton.interactable = seated >= 2;
    }

    private void UpdateGameHud()
    {
        int myId = base.ClientManager.Connection.ClientId;
        bool amAttacker = (myId == CurrentAttackerClientId.Value);
        bool amDefender = (myId == CurrentDefenderClientId.Value);

        if (gameStatusText != null)
        {
            string limitInfo = FirstBitoHappened.Value ? "" : " (первый отбой до 5 карт)";
            if (amDefender)
                gameStatusText.text = IsDefenderTaking.Value
                    ? "<color=#f87171>ты берёшь (карты)</color>"
                    : "<color=#facc15>тебя бьют, защищайся! выбери карту (красным) и кликни по карте на столе</color>";
            else if (amAttacker)
                gameStatusText.text = $"<color=#4ade80>твой ход, атакуй или подкидывай{limitInfo}</color>";
            else
                gameStatusText.text = TablePairs.Count > 0 ? $"можно подкинуть карту{limitInfo}" : "ожидание хода соперника";
        }

        bool hasUndefended = TablePairs.Any(p => !p.IsDefended);
        bool canPressBito = !amDefender && TablePairs.Count > 0 && (!hasUndefended || IsDefenderTaking.Value);
        if (passBitoButton != null)
            passBitoButton.gameObject.SetActive(canPressBito);

        bool canPressTake = amDefender && hasUndefended && !IsDefenderTaking.Value;
        if (takeCardsButton != null)
            takeCardsButton.gameObject.SetActive(canPressTake);
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerToggleDeckSize(NetworkConnection sender = null)
    {
        if (IsGameActive.Value || hostChair == null || hostChair.Occupant != sender) return;
        DeckSize.Value = (DeckSize.Value == 36) ? 52 : 36;
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerStartGame(NetworkConnection sender = null)
    {
        Debug.Log($"[Durak SERVER] Нажата кнопка старта! sender={(sender != null ? sender.ClientId.ToString() : "null")}, IsGameActive={IsGameActive.Value}");
        if (IsGameActive.Value || hostChair == null || hostChair.Occupant != sender) return;

        _activePlayers.Clear();
        _playerSeatMap.Clear();
        SeatCardCounts.Clear();

        if (hostChair.Occupant != null)
        {
            _activePlayers.Add(hostChair.Occupant);
            _playerSeatMap[hostChair.Occupant] = 0;
        }

        if (otherChairs != null)
        {
            for (int i = 0; i < otherChairs.Length; i++)
            {
                if (otherChairs[i] != null && otherChairs[i].Occupant != null)
                {
                    _activePlayers.Add(otherChairs[i].Occupant);
                    _playerSeatMap[otherChairs[i].Occupant] = i + 1;
                }
            }
        }
        Debug.Log($"[Durak SERVER] hostChair={(hostChair != null)}, Occupant={(hostChair?.Occupant?.ClientId)}, ActivePlayers={_activePlayers.Count}");

        if (_activePlayers.Count < 2) return;

        IsGameActive.Value = true;
        FirstBitoHappened.Value = false;
        TablePairs.Clear();
        _passedPlayers.Clear();
        IsDefenderTaking.Value = false;

        BuildAndShuffleDeck(DeckSize.Value);
        TrumpCard.Value = _serverDeck[_serverDeck.Count - 1];

        _serverHands.Clear();
        foreach (var conn in _activePlayers)
        {
            var hand = new List<DurakCard>();
            for (int i = 0; i < 6 && _serverDeck.Count > 0; i++)
            {
                hand.Add(_serverDeck[0]);
                _serverDeck.RemoveAt(0);
            }
            _serverHands[conn] = hand;
            SeatCardCounts[_playerSeatMap[conn]] = hand.Count;
            TargetSyncHand(conn, hand.ToArray());
        }

        DeckRemainingCount.Value = _serverDeck.Count;
        DetermineFirstAttacker();
        OnTableVisualsDirty?.Invoke();
    }

    private void BuildAndShuffleDeck(int size)
    {
        _serverDeck.Clear();
        CardRank startRank = (size == 52) ? CardRank.Two : CardRank.Six;
        foreach (CardSuit suit in System.Enum.GetValues(typeof(CardSuit)))
            for (CardRank rank = startRank; rank <= CardRank.Ace; rank++)
                _serverDeck.Add(new DurakCard(suit, rank));

        for (int i = _serverDeck.Count - 1; i > 0; i--)
        {
            int rnd = Random.Range(0, i + 1);
            (_serverDeck[i], _serverDeck[rnd]) = (_serverDeck[rnd], _serverDeck[i]);
        }
    }

    private void DetermineFirstAttacker()
    {
        CardSuit trump = TrumpCard.Value.Suit;
        int bestIndex = 0;
        CardRank lowestTrump = (CardRank)99;

for (int i = 0; i < _activePlayers.Count; i++)
        {
            foreach (var card in _serverHands[_activePlayers[i]])
            {
                if (card.Suit == trump && card.Rank < lowestTrump)
                {
                    lowestTrump = card.Rank;
                    bestIndex = i;
                }
            }
        }
        SetTurnParticipants(bestIndex);
    }
    private void SetTurnParticipants(int attackerIdx)
    {
        int defenderIdx = (attackerIdx + 1) % _activePlayers.Count;
        CurrentAttackerClientId.Value = _activePlayers[attackerIdx].ClientId;
        CurrentDefenderClientId.Value = _activePlayers[defenderIdx].ClientId;
        _defenderInitialHandCount = _serverHands[_activePlayers[defenderIdx]].Count;
        IsDefenderTaking.Value = false;
        _passedPlayers.Clear();
    }
    [ServerRpc(RequireOwnership = false)]
    public void ServerPlayCard(DurakCard card, int targetPairIndex = -1, NetworkConnection sender = null)
    {
        if (!IsGameActive.Value || sender == null || !_serverHands.ContainsKey(sender)) return;
        var hand = _serverHands[sender];
        if (!hand.Contains(card)) return;
        int maxCardsOnTable = FirstBitoHappened.Value ? 6 : 5;
        int maxAllowedAttackCards = Mathf.Min(maxCardsOnTable, _defenderInitialHandCount);
        bool isDefender = (sender.ClientId == CurrentDefenderClientId.Value);
        if (isDefender && !IsDefenderTaking.Value)
        {
            if (targetPairIndex == -1)
            {
                bool canTransfer = TablePairs.Count > 0
                && TablePairs.All(p => !p.IsDefended && p.AttackCard.Rank == card.Rank);
                if (canTransfer)
                {
                    int currentDefIdx = _activePlayers.FindIndex(c => c.ClientId == sender.ClientId);
                    int nextDefIdx = (currentDefIdx + 1) % _activePlayers.Count;
                    int nextPlayerCards = _serverHands[_activePlayers[nextDefIdx]].Count;
                    if (nextPlayerCards >= TablePairs.Count + 1 && (TablePairs.Count + 1) <= maxCardsOnTable)
                    {
                        hand.Remove(card);
                        TablePairs.Add(new TablePair { AttackCard = card, IsDefended = false });
                        UpdatePlayerHandSync(sender);
                        SetTurnParticipants(currentDefIdx);
                        CheckWinCondition(sender);
                    }
                }
                return;
            }
            if (targetPairIndex >= 0 && targetPairIndex < TablePairs.Count)
            {
                TablePair targetPair = TablePairs[targetPairIndex];
                if (!targetPair.IsDefended && card.CanBeat(targetPair.AttackCard, TrumpCard.Value.Suit))
                {
                    hand.Remove(card);
                    targetPair.DefenseCard = card;
                    targetPair.IsDefended = true;
                    TablePairs[targetPairIndex] = targetPair;
                    _passedPlayers.Clear();
                    UpdatePlayerHandSync(sender);
                    CheckWinCondition(sender);
                }
            }
            return;
        }
        if (!isDefender)
        {
            if (TablePairs.Count >= maxAllowedAttackCards) return;
            if (TablePairs.Count == 0)
            {
                if (sender.ClientId != CurrentAttackerClientId.Value) return;
            }
            else
            {
                bool rankExistsOnTable = TablePairs.Any(p => p.AttackCard.Rank == card.Rank || (p.IsDefended && p.DefenseCard.Rank == card.Rank));
                if (!rankExistsOnTable) return;
            }
            hand.Remove(card);
            TablePairs.Add(new TablePair { AttackCard = card, IsDefended = false });
            _passedPlayers.Clear();
            UpdatePlayerHandSync(sender);
            CheckWinCondition(sender);
        }
    }
    [ServerRpc(RequireOwnership = false)]
    public void ServerPressTake(NetworkConnection sender = null)
    {
        if (!IsGameActive.Value || sender == null) return;
        if (sender.ClientId != CurrentDefenderClientId.Value) return;
        if (TablePairs.Count == 0 || !TablePairs.Any(p => !p.IsDefended)) return;
        IsDefenderTaking.Value = true;
        _passedPlayers.Clear();
    }
    [ServerRpc(RequireOwnership = false)]
    public void ServerPressBito(NetworkConnection sender = null)
    {
        if (!IsGameActive.Value || sender == null) return;
        if (sender.ClientId == CurrentDefenderClientId.Value) return;
        if (TablePairs.Count == 0) return;
        bool hasUndefended = TablePairs.Any(p => !p.IsDefended);
        if (hasUndefended && !IsDefenderTaking.Value) return;
        _passedPlayers.Add(sender);
        int attackersCount = _activePlayers.Count - 1;
        if (_passedPlayers.Count >= attackersCount || (sender.ClientId == CurrentAttackerClientId.Value && _activePlayers.Count == 2))
        {
            FinishRound();
        }
    }
    private void FinishRound()
    {
        int defenderIdx = _activePlayers.FindIndex(c => c.ClientId == CurrentDefenderClientId.Value);
        int attackerIdx = _activePlayers.FindIndex(c => c.ClientId == CurrentAttackerClientId.Value);
        NetworkConnection defenderConn = _activePlayers[defenderIdx];
        if (IsDefenderTaking.Value)
        {
            var defHand = _serverHands[defenderConn];
            foreach (var pair in TablePairs)
            {
                defHand.Add(pair.AttackCard);
                if (pair.IsDefended)
                    defHand.Add(pair.DefenseCard);
            }
            TablePairs.Clear();
            RefillHands(attackerIdx, defenderIdx);
            int nextAttackerIdx = (defenderIdx + 1) % _activePlayers.Count;
            SetTurnParticipants(nextAttackerIdx);
        }
        else
        {
            TablePairs.Clear();
            if (!FirstBitoHappened.Value)
                FirstBitoHappened.Value = true;
            RefillHands(attackerIdx, defenderIdx);
            SetTurnParticipants(defenderIdx);
        }
        CheckAllPlayersWinState();
    }
    private void RefillHands(int attackerIdx, int defenderIdx)
    {
        List<int> drawOrder = new List<int>();
        for (int i = 0; i < _activePlayers.Count; i++)
        {
            int idx = (attackerIdx + i) % _activePlayers.Count;
            if (idx != defenderIdx) drawOrder.Add(idx);
        }
        drawOrder.Add(defenderIdx);
        foreach (int idx in drawOrder)
        {
            NetworkConnection conn = _activePlayers[idx];
            var hand = _serverHands[conn];
            while (hand.Count < 6 && _serverDeck.Count > 0)
            {
                hand.Add(_serverDeck[0]);
                _serverDeck.RemoveAt(0);
            }
            UpdatePlayerHandSync(conn);
        }
        DeckRemainingCount.Value = _serverDeck.Count;
    }
    private void UpdatePlayerHandSync(NetworkConnection conn)
    {
        if (_serverHands.TryGetValue(conn, out var hand) && _playerSeatMap.TryGetValue(conn, out int seatIdx))
        {
            SeatCardCounts[seatIdx] = hand.Count;
            TargetSyncHand(conn, hand.ToArray());
        }
    }
    private void CheckWinCondition(NetworkConnection conn)
    {
        if (_serverDeck.Count == 0 && _serverHands[conn].Count == 0)
            CheckAllPlayersWinState();
    }
    private void CheckAllPlayersWinState()
    {
        if (_serverDeck.Count > 0) return;

        for (int i = _activePlayers.Count - 1; i >= 0; i--)
        {
            if (_serverHands[_activePlayers[i]].Count == 0)
                _activePlayers.RemoveAt(i);
        }

        if (_activePlayers.Count <= 1)
        {
            string loserName = "Никто (Ничья!)";
            if (_activePlayers.Count == 1 && _activePlayers[0].FirstObject != null)
            {
                if (_activePlayers[0].FirstObject.TryGetComponent(out PlayerNickname nick) && !string.IsNullOrEmpty(nick.CurrentNickname))
                    loserName = nick.CurrentNickname;
                else
                    loserName = $"Игрок #{_activePlayers[0].ClientId}";
            }

            StartCoroutine(ServerEndMatchRoutine(loserName));
        }
    }
    private IEnumerator ServerEndMatchRoutine(string loserName)
    {
        IsGameActive.Value = false;
        ObserversGameOver(loserName);

        yield return new WaitForSeconds(postGameDelay);

        // Полная очистка стола и колоды на сервере
        TablePairs.Clear();
        SeatCardCounts.Clear();
        DeckRemainingCount.Value = 0;
        CurrentAttackerClientId.Value = -1;
        CurrentDefenderClientId.Value = -1;
        IsDefenderTaking.Value = false;
        _serverDeck.Clear();
        _serverHands.Clear();
        _activePlayers.Clear();

        ObserversClearTableAfterMatch();
    }
    private IEnumerator ServerAbortMatchRoutine(string reasonMessage)
    {
        IsGameActive.Value = false;
        ObserversGameAborted(reasonMessage);

        yield return new WaitForSeconds(postGameDelay);

        // Полная очистка стола и колоды на сервере
        TablePairs.Clear();
        SeatCardCounts.Clear();
        DeckRemainingCount.Value = 0;
        CurrentAttackerClientId.Value = -1;
        CurrentDefenderClientId.Value = -1;
        IsDefenderTaking.Value = false;
        _serverDeck.Clear();
        _serverHands.Clear();
        _activePlayers.Clear();

        ObserversClearTableAfterMatch();
    }

    [ObserversRpc]
    private void ObserversGameAborted(string reasonMessage)
    {
        _isShowingGameOverBanner = true;

        if (gameHudPanel != null)
            gameHudPanel.SetActive(false);

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            if (gameOverText != null)
                gameOverText.text = reasonMessage;
        }
    }


    [TargetRpc]
    private void TargetSyncHand(NetworkConnection conn, DurakCard[] cards)
    {
        LocalHand = new List<DurakCard>(cards);
        OnTableVisualsDirty?.Invoke();
    }

    [ObserversRpc]
    private void ObserversGameOver(string loserName)
    {
        _isShowingGameOverBanner = true;

        if (gameHudPanel != null)
            gameHudPanel.SetActive(false);

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            if (gameOverText != null)
                gameOverText.text = $"{loserName}";
        }
    }

    [ObserversRpc]
    private void ObserversClearTableAfterMatch()
    {
        _isShowingGameOverBanner = false;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        LocalHand.Clear();
        OnTableVisualsDirty?.Invoke();
    }
}
