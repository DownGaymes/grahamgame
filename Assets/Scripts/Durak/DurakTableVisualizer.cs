using System.Collections.Generic;
using UnityEngine;

public class DurakTableVisualizer : MonoBehaviour
{
    [Header("Префаб и точки на столе")]
    public DurakCardVisual cardPrefab;
    public Transform deckPoint;
    public Transform tableCenterPoint;

    [Header("Настройки раскладки")]
    public float handCardSpacing = 0.09f;  // Расстояние между картами в руке
    public float tableCardSpacing = 0.16f; // Расстояние между картами на столе
    public KeyCode freeCursorKey = KeyCode.Mouse1; // Зажать ПКМ для выбора карт

    private readonly List<GameObject> _spawnedVisuals = new List<GameObject>();
    private DurakCardVisual _hoveredCard;
    private DurakCardVisual _selectedHandCard;

    private void Start()
    {
        if (DurakGameManager.Instance != null)
        {
            DurakGameManager.Instance.OnTableVisualsDirty += RebuildAllCards;
            DurakGameManager.Instance.IsGameActive.OnChange += (_, __, ___) => RebuildAllCards();
            DurakGameManager.Instance.DeckRemainingCount.OnChange += (_, __, ___) => RebuildAllCards();
        }
    }

    private void Update()
    {
        if (DurakGameManager.Instance == null || !DurakGameManager.Instance.IsGameActive.Value) return;
        if (PlayerChairSit.LocalPlayer == null || !PlayerChairSit.LocalPlayer.IsSitting) return;
        if (NicknameUIManager.IsNicknamePanelOpen) return;

        // Если зажат Alt — даём свободный курсор для нажатия UI-кнопок мышкой, иначе крутим головой как обычно
        bool holdAlt = Input.GetKey(KeyCode.LeftAlt);
        if (holdAlt && Cursor.lockState != CursorLockMode.None)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (!holdAlt && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Camera cam = PlayerNickname.LocalPlayerCamera != null ? PlayerNickname.LocalPlayerCamera : Camera.main;
        if (cam == null) return;

        var gm = DurakGameManager.Instance;
        int myId = gm.ClientManager.Connection.ClientId;
        bool amDefender = (myId == gm.CurrentDefenderClientId.Value) && !gm.IsDefenderTaking.Value;

        // Горячая клавиша Space для кнопок "Бито" / "Взять"
        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (amDefender && gm.takeCardsButton != null && gm.takeCardsButton.gameObject.activeInHierarchy)
                gm.ServerPressTake();
            else if (!amDefender && gm.passBitoButton != null && gm.passBitoButton.gameObject.activeInHierarchy)
                gm.ServerPressBito();
        }

        // Луч идёт либо по курсору (если зажат Alt), либо всегда из центра экрана по прицелу!
        Ray ray = holdAlt
            ? cam.ScreenPointToRay(Input.mousePosition)
            : new Ray(cam.transform.position, cam.transform.forward);

        DurakCardVisual hitCard = null;
        RaycastHit[] hits = Physics.RaycastAll(ray, 5f);
        foreach (var hit in hits)
        {
            DurakCardVisual visual = hit.collider.GetComponentInParent<DurakCardVisual>();
            if (visual == null) continue;

            if (!visual.IsOnTable && visual.IsFaceUp && gm.LocalHand.Contains(visual.CardData))
            {
                hitCard = visual;
                break;
            }
            else if (amDefender && _selectedHandCard != null && visual.IsOnTable && visual.TablePairIndex >= 0)
            {
                var pair = gm.TablePairs[visual.TablePairIndex];
                if (!pair.IsDefended && _selectedHandCard.CardData.CanBeat(pair.AttackCard, gm.TrumpCard.Value.Suit))
                {
                    hitCard = visual;
                    break;
                }
            }
        }

        if (_hoveredCard != hitCard)
        {
            if (_hoveredCard != null) _hoveredCard.SetHovered(false);
            _hoveredCard = hitCard;
            if (_hoveredCard != null) _hoveredCard.SetHovered(true);
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (_hoveredCard != null)
            {
                if (!_hoveredCard.IsOnTable)
                {
                    if (!amDefender)
                    {
                        gm.ServerPlayCard(_hoveredCard.CardData, -1);
                        ClearHoverAndSelection();
                    }
                    else
                    {
                        if (_selectedHandCard == _hoveredCard)
                        {
                            gm.ServerPlayCard(_selectedHandCard.CardData, -1);
                            ClearHoverAndSelection();
                        }
                        else
                        {
                            if (_selectedHandCard != null) _selectedHandCard.SetSelected(false);
                            _selectedHandCard = _hoveredCard;
                            _selectedHandCard.SetSelected(true);
                        }
                    }
                }
                else if (amDefender && _selectedHandCard != null && _hoveredCard.IsOnTable)
                {
                    gm.ServerPlayCard(_selectedHandCard.CardData, _hoveredCard.TablePairIndex);
                    ClearHoverAndSelection();
                }
            }
            else if (_selectedHandCard != null)
            {
                _selectedHandCard.SetSelected(false);
                _selectedHandCard = null;
            }
        }
    }

    private void ClearHoverAndSelection()
    {
        if (_hoveredCard != null) { _hoveredCard.SetHovered(false); _hoveredCard = null; }
        if (_selectedHandCard != null) { _selectedHandCard.SetSelected(false); _selectedHandCard = null; }
    }

    public void RebuildAllCards()
    {
        ClearHoverAndSelection();

        foreach (var obj in _spawnedVisuals)
            if (obj != null) Destroy(obj);
        _spawnedVisuals.Clear();

        var gm = DurakGameManager.Instance;
        if (gm == null || !gm.IsGameActive.Value || cardPrefab == null) return;

        // 1. Козырь и колода (просто копируют позицию и поворот deckPoint)
        if (deckPoint != null && gm.DeckRemainingCount.Value > 0)
        {
            var trumpObj = Instantiate(cardPrefab, deckPoint.position, deckPoint.rotation * Quaternion.Euler(0f, 90f, 180f));
            trumpObj.Setup(gm.TrumpCard.Value, true, true);
            _spawnedVisuals.Add(trumpObj.gameObject);

            if (gm.DeckRemainingCount.Value > 1)
            {
                Vector3 topPos = deckPoint.position + deckPoint.up * 0.005f + deckPoint.forward * 0.03f;
                var deckTop = Instantiate(cardPrefab, topPos, deckPoint.rotation);
                deckTop.Setup(default, false, true);
                _spawnedVisuals.Add(deckTop.gameObject);
            }
        }


        // 2. Карты в центре стола (лицом вверх)
        if (tableCenterPoint != null)
        {
            int count = gm.TablePairs.Count;
            float startX = -(count - 1) * tableCardSpacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                var pair = gm.TablePairs[i];
                Vector3 basePos = tableCenterPoint.position + tableCenterPoint.right * (startX + i * tableCardSpacing) + tableCenterPoint.up * 0.002f;

                var atkObj = Instantiate(cardPrefab, basePos, tableCenterPoint.rotation * Quaternion.Euler(0f, 0f, 180f));
                atkObj.Setup(pair.AttackCard, true, true, i);
                _spawnedVisuals.Add(atkObj.gameObject);

                if (pair.IsDefended)
                {
                    Vector3 defPos = basePos + tableCenterPoint.right * 0.02f + tableCenterPoint.up * 0.003f - tableCenterPoint.forward * 0.02f;
                    var defObj = Instantiate(cardPrefab, defPos, tableCenterPoint.rotation * Quaternion.Euler(0f, 15f, 180f));
                    defObj.Setup(pair.DefenseCard, true, true, -1);
                    _spawnedVisuals.Add(defObj.gameObject);
                }
            }
        }

        // 3. Руки игроков
        RenderSeatHand(0, gm.hostChair);
        if (gm.otherChairs != null)
        {
            for (int i = 0; i < gm.otherChairs.Length; i++)
                RenderSeatHand(i + 1, gm.otherChairs[i]);
        }
    }

    private void RenderSeatHand(int seatIndex, ChairSeat chair)
    {
        if (chair == null || !chair.IsOccupied.Value) return;
        if (chair.handPoint == null)
        {
            Debug.LogWarning($"[Durak] У стула '{chair.seatName}' не назначен Hand Point!");
            return;
        }

        var gm = DurakGameManager.Instance;
        bool isMySeat = PlayerChairSit.LocalPlayer != null && PlayerChairSit.LocalPlayer.IsSittingOn(chair);

        if (isMySeat)
        {
            // Твои карты: строго берут позицию и поворот handPoint!
            int count = gm.LocalHand.Count;
            float startX = -(count - 1) * handCardSpacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = chair.handPoint.position
                            + chair.handPoint.right * (startX + i * handCardSpacing)
                            + chair.handPoint.up * (i * 0.001f);

                Quaternion rot = chair.handPoint.rotation;

                var cardObj = Instantiate(cardPrefab, pos, rot);
                cardObj.Setup(gm.LocalHand[i], true, false);
                cardObj.SetBasePosition(pos);
                _spawnedVisuals.Add(cardObj.gameObject);
            }
        }
        else if (gm.SeatCardCounts.TryGetValue(seatIndex, out int oppCount) && oppCount > 0)
        {
            // Карты соперника: берут позицию handPoint и переворачиваются рубашкой вверх (180 по Z)
            float startX = -(oppCount - 1) * (handCardSpacing * 0.8f) * 0.5f;

            for (int i = 0; i < oppCount; i++)
            {
                Vector3 pos = chair.handPoint.position
                            + chair.handPoint.right * (startX + i * handCardSpacing * 0.8f)
                            + chair.handPoint.up * (i * 0.001f);

                Quaternion rot = chair.handPoint.rotation * Quaternion.Euler(0f, 0f, 180f);

                var cardObj = Instantiate(cardPrefab, pos, rot);
                cardObj.Setup(default, false, false);
                cardObj.SetBasePosition(pos);
                _spawnedVisuals.Add(cardObj.gameObject);
            }
        }
    }
}
