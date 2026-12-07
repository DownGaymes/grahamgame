using UnityEngine;

public class DurakCardVisual : MonoBehaviour
{
    public SpriteRenderer frontRenderer;
    public SpriteRenderer backRenderer;
    public Outline outline; // Компонент из Quick Outline

    public DurakCard CardData { get; private set; }
    public bool IsFaceUp { get; private set; }
    public bool IsOnTable { get; private set; } // Лежит ли карта уже на столе
    public int TablePairIndex { get; private set; } = -1; // Индекс пары на столе (для отбития)

    private Vector3 _baseLocalPos;
    private bool _isHovered;
    private bool _isSelected;

    private void Awake()
    {
        if (outline == null)
            outline = GetComponentInChildren<Outline>(true);

        if (outline != null)
            outline.enabled = false;
    }

    public void Setup(DurakCard card, bool faceUp, bool onTable = false, int pairIndex = -1)
    {
        CardData = card;
        IsFaceUp = faceUp;
        IsOnTable = onTable;
        TablePairIndex = pairIndex;

        if (frontRenderer != null)
            frontRenderer.sprite = faceUp ? DurakCardSprites.GetCardSprite(card) : null;

        if (backRenderer != null)
            backRenderer.sprite = DurakCardSprites.GetBackSprite();

        //transform.localRotation = faceUp ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
        UpdateVisualState();
    }

    public void SetBasePosition(Vector3 localPos)
    {
        _baseLocalPos = localPos;
        transform.localPosition = localPos;
    }

    public void SetHovered(bool hovered)
    {
        if (_isHovered == hovered) return;
        _isHovered = hovered;
        UpdateVisualState();
    }

    public void SetSelected(bool selected)
    {
        if (_isSelected == selected) return;
        _isSelected = selected;
        UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        // Только подсветка Quick Outline (без сдвига карты)
        if (outline != null)
        {
            if (_isSelected)
            {
                outline.enabled = true;
                outline.OutlineColor = Color.red; // Выбрана ЛКМ — горит красным
            }
            else if (_isHovered)
            {
                outline.enabled = true;
                outline.OutlineColor = Color.yellow; // Наведена мышка — горит жёлтым
            }
            else
            {
                outline.enabled = false;
            }
        }
    }
}

