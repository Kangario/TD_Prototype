using System;

namespace Game.Logic
{
    public sealed class Starter
    {
        public double StartTime { get; }
        public bool IntroWaves { get; }
        public int InitialEnergy { get; }
        public int EnergyStep { get; }
        public double PreparationTime { get; }
        public int TickRate { get; }
        public bool OfferSkills { get; }
        public int StartingGold { get; }

        public Starter(double startTime, int initialEnergy, int energyStep, double preparationTime, int tickRate = 20,
            bool offerSkills = true, int startingGold = Room.DefaultGold, bool introWaves = false)
        {
            if (tickRate <= 0) throw new ArgumentOutOfRangeException(nameof(tickRate));
            if (startingGold < 0) throw new ArgumentOutOfRangeException(nameof(startingGold));
            StartingGold = startingGold;
            if (!IsDuration(startTime)) throw new ArgumentOutOfRangeException(nameof(startTime));
            if (initialEnergy <= 0) throw new ArgumentOutOfRangeException(nameof(initialEnergy));
            if (energyStep < 0) throw new ArgumentOutOfRangeException(nameof(energyStep));
            if (!IsDuration(preparationTime)) throw new ArgumentOutOfRangeException(nameof(preparationTime));

            IntroWaves = introWaves;
            StartTime = startTime;
            InitialEnergy = initialEnergy;
            EnergyStep = energyStep;
            PreparationTime = preparationTime;
            TickRate = tickRate;
            OfferSkills = offerSkills;
        }

        private static bool IsDuration(double value) => value >= 0 && !double.IsInfinity(value);

        // Подписка в configureScene позволяет получить WaveEnded(0) и при StartTime = 0.
        public CoreLogic Start(World world = null, Action<CoreLogic> configureScene = null,
            Func<IWaveObserver> createWaveObserver = null)
        {
            var core = new CoreLogic(world ?? new World(), this);
            configureScene?.Invoke(core);
            core.Waves.Start(createWaveObserver);
            return core;
        }
    }
}
