using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Identificador de cada mejora de la tienda.</summary>
    public enum UpgradeId { Speed, MoreFruit, GoldenChance, Vacuum, VacuumCapacity, HoleRange, FruitType, HoleSize, VacuumPower, BreakWall, DayLength }

    /// <summary>Monedas (salen de la fruta, pagan la cuota) o Puntos (salen de los objetos).</summary>
    public enum Currency { Coins, Points }

    public enum GamePhase { Menu, Day, Night, Summary, GameOver, Victory, Relocate }

    public enum EdibleKind { Fruit, Object }

    /// <summary>Capas de física usadas por el juego (se configuran por índice en GameManager).</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Player = 8;
        public const int Ground = 9;
        public const int Coin = 10;
        public const int HoleBlocker = 11;
        public const int Structure = 12;
    }
}
