using System;

namespace Game.Logic
{
    public enum WaveState { Start, Battle, Preparation }

    public interface IWaveObserver
    {
        void OnWaveUpdated(Waves waves);
    }

    public sealed class Waves
    {
        public static bool IsBossWave(int wave) => wave > 0 && wave % 5 == 0;

        private static readonly int[] IntroCounts = { 2, 4, 8 };
        private readonly Starter settings;
        private readonly Room room;
        private IWaveObserver observer;
        private double remainingTicks;

        public int WaveIndex { get; private set; }
        public WaveState State { get; private set; } = WaveState.Start;
        public int Energy { get; private set; }
        public double TimeRemaining => remainingTicks / settings.TickRate;

        // Аргумент — индекс завершённой волны. Состояние уже обновлено.
        public event Action<int> WaveEnded;

        internal Waves(Starter settings, Room room)
        {
            this.settings = settings;
            this.room = room;
            remainingTicks = settings.StartTime * settings.TickRate;
            Energy = settings.InitialEnergy;
        }

        internal void Start(Func<IWaveObserver> createObserver)
        {
            observer = createObserver?.Invoke();
            PrepareWave(1);
            if (remainingTicks == 0)
                BeginBattle();
            else
                observer?.OnWaveUpdated(this);
        }

        internal void Tick()
        {
            double ticks = 1;
            if (State != WaveState.Battle)
            {
                double elapsed = Math.Min(remainingTicks, ticks);
                remainingTicks -= elapsed;
                ticks -= elapsed;
                if (remainingTicks > 1e-9)
                {
                    observer?.OnWaveUpdated(this);
                    return;
                }
                BeginBattle();
                if (ticks <= 1e-9)
                    return;
            }

            room.AdvancePortals(ticks / settings.TickRate, WaveIndex);
            if (!room.BattleCleared())
                return;

            int completed = WaveIndex;
            State = WaveState.Preparation;
            remainingTicks = settings.PreparationTime * settings.TickRate;
            PrepareWave(WaveIndex + 1);
            if (settings.OfferSkills && remainingTicks > 0) room.Inventory.OpenShop();
            if (remainingTicks == 0)
                BeginBattle();
            else
                observer?.OnWaveUpdated(this);
            WaveEnded?.Invoke(completed);
        }

        private void PrepareWave(int wave)
        {
            int difficulty = wave - (settings.IntroWaves ? IntroCounts.Length : 0);
            if (difficulty <= 0)
            {
                Energy = room.PreparePortals(wave, 0, 1, IntroCounts[wave - 1]);
                return;
            }

            // Restart the original budget curve after the introductory waves.
            Energy = difficulty == 1 ? settings.InitialEnergy :
                (int)Math.Min(int.MaxValue, (long)Energy + settings.EnergyStep + difficulty - 2);
            room.PreparePortals(wave, Energy, difficulty);
        }

        private void BeginBattle()
        {
            remainingTicks = 0;
            room.Inventory.EndShop();
            State = WaveState.Battle;
            WaveIndex++;
            observer?.OnWaveUpdated(this);
            if (WaveIndex == 1)
                WaveEnded?.Invoke(0);
        }
    }
}
