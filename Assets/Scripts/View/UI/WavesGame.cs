using System;
using Game.Logic;

namespace Game.View
{
    public sealed class WavesGame : IWaveObserver
    {
        private WaveState state;
        private long seconds = -1;

        public event Action StageChanged;
        public event Action TimerChanged;

        public int WaveIndex { get; private set; } = -1;
        public string WaveText { get; private set; }
        public string TimerText { get; private set; }
        public string StageText { get; private set; }
        public bool IsBattle => state == WaveState.Battle;

        public void OnWaveUpdated(Waves waves)
        {
            bool stageChanged = WaveIndex != waves.WaveIndex || state != waves.State;
            if (stageChanged)
            {
                WaveIndex = waves.WaveIndex;
                state = waves.State;
                WaveText = $"Wave {WaveIndex}";
                StageText = state switch
                {
                    WaveState.Battle => "BATTLE",
                    WaveState.Preparation => "Preparation",
                    _ => string.Empty
                };
            }

            long remaining = IsBattle ? -1 : (long)Math.Ceiling(waves.TimeRemaining - 1e-9);
            if (seconds != remaining)
            {
                seconds = remaining;
                TimerText = IsBattle ? string.Empty : $"{seconds / 60:00}:{seconds % 60:00}";
                TimerChanged?.Invoke();
            }

            if (stageChanged)
                StageChanged?.Invoke();
        }
    }
}
