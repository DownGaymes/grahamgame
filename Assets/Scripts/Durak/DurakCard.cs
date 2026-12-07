using System;

public enum CardSuit : byte
{
    Hearts = 0,   // Черви
    Diamonds = 1, // Бубны
    Clubs = 2,    // Трефы
    Spades = 3    // Пики
}

public enum CardRank : byte
{
    Two = 2,
    Three = 3,
    Four = 4,
    Five = 5,
    Six = 6,
    Seven = 7,
    Eight = 8,
    Nine = 9,
    Ten = 10,
    Jack = 11,  // Валет
    Queen = 12, // Дама
    King = 13,  // Король
    Ace = 14    // Туз
}

[Serializable]
public struct DurakCard : IEquatable<DurakCard>
{
    public CardSuit Suit;
    public CardRank Rank;

    public DurakCard(CardSuit suit, CardRank rank)
    {
        Suit = suit;
        Rank = rank;
    }

    // Проверка: может ли ЭТА карта побить карту target при козыре trump
    public bool CanBeat(DurakCard target, CardSuit trump)
    {
        if (Suit == target.Suit)
            return Rank > target.Rank;

        if (Suit == trump && target.Suit != trump)
            return true;

        return false;
    }

    public bool Equals(DurakCard other) => Suit == other.Suit && Rank == other.Rank;
    public override bool Equals(object obj) => obj is DurakCard other && Equals(other);
    public override int GetHashCode() => HashCode.Combine((int)Suit, (int)Rank);
    public override string ToString() => $"{Rank}_{Suit}";
}

[Serializable]
public struct TablePair
{
    public DurakCard AttackCard;
    public DurakCard DefenseCard;
    public bool IsDefended;
}
