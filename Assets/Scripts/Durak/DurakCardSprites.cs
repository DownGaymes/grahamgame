using System.Collections.Generic;
using UnityEngine;

public static class DurakCardSprites
{
    private static readonly Dictionary<DurakCard, Sprite> _cache = new Dictionary<DurakCard, Sprite>();
    private static Sprite _backSprite;

    public static Sprite GetCardSprite(DurakCard card)
    {
        if (_cache.TryGetValue(card, out Sprite cached))
            return cached;

        string rankFileName = card.Rank switch
        {
            CardRank.Jack => "valet",
            CardRank.Queen => "dama",
            CardRank.King => "king",
            CardRank.Ace => "tuz",
            _ => ((int)card.Rank).ToString() // "2" .. "10"
        };

        string path = $"Cards/{card.Suit}/{rankFileName}";
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
            Debug.LogWarning($"[Durak] Не найден спрайт карты по пути: Resources/{path}");

        _cache[card] = sprite;
        return sprite;
    }

    public static Sprite GetBackSprite()
    {
        if (_backSprite == null)
            _backSprite = Resources.Load<Sprite>("Cards/back");
        return _backSprite;
    }
}
