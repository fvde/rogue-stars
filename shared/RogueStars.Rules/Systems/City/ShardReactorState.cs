using System;
using System.Collections.Generic;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Core
{
    public sealed partial class GameState
    {
        /// <summary>Fusion Reactor jobs (City workstream, ShardReactorSystem).</summary>
        public ShardReactorState Reactor = new ShardReactorState();
    }
}

namespace RogueStars.Rules.Systems
{
    /// <summary>What a Fusion Reactor job fuses: alien copies or blueprint copies (always into the same kind).</summary>
    public enum ReactorKind { Alien = 0, Blueprint = 1 }

    [Serializable]
    public sealed class ReactorJob
    {
        public string Id;
        public ReactorKind Kind;
        public string SourceId;
        public string TargetId;
        public int Units;
        /// <summary>Source copies and fuel paid at the start, target copies paid at the collect.</summary>
        public long SourceCopies;
        public string FuelCurrency;
        public long Fuel;
        public long OutputCopies;
        public string TimerId;
        public long StartMs;
    }

    [Serializable]
    public sealed class ShardReactorState
    {
        public List<ReactorJob> Jobs = new List<ReactorJob>();
        public int NextId;
    }

    /// <summary>A job's price before it starts (screen preview and the start handler).</summary>
    [Serializable]
    public sealed class ReactorQuote
    {
        /// <summary>Null when the job is possible in principle; otherwise why not (wrong kind, not a higher rarity, …).</summary>
        public string Error;
        public long SourceCopies;
        public string FuelCurrency;
        public long Fuel;
        public long OutputCopies;
        public long DurationMs;
    }
}
