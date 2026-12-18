// Ускорение игры x1, x2, x4, x8, x16, x32 через Time.timeScale: ускоряется всё, что идёт по игровому времени -
// симуляция (StartGame: Core.Update(Time.deltaTime)), движение и анимации юнитов, частицы, таймеры волн, шейдеры.
// Камера и выделение живут на unscaled-времени и остаются отзывчивыми.
// Клавиши: "-" медленнее, "=" / "+" быстрее, "0" - обычная скорость. Панель кнопок строится в UIDocument HUD
// (стиль UI/Uss/GameSpeed.uss), клики по ней не уходят в мир (GameHUD.IsOverMenu).
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.View
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameSpeed : MonoBehaviour
    {
        public static readonly int[] Steps = { 1, 2, 4, 8, 16, 32 };
        private const float DefaultMaxDelta = 1f / 3f;

        [SerializeField] private StyleSheet style;

        private VisualElement panel;
        private Button[] buttons;
        private int index;

        public int Multiplier => Steps[index];

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            if (style != null && !root.styleSheets.Contains(style))
                root.styleSheets.Add(style);

            panel = new VisualElement { name = "speed-panel" };
            panel.AddToClassList("plaque");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("speed");
            icon.AddToClassList("speed-icon");
            panel.Add(icon);

            buttons = new Button[Steps.Length];
            for (int i = 0; i < Steps.Length; i++)
            {
                int step = i;
                var button = new Button(() => Set(step))
                {
                    name = "speed-" + Steps[i],
                    text = "×" + Steps[i],
                    tooltip = "Game speed ×" + Steps[i] + "  (- / +, 0 to reset)",
                    focusable = false,
                };
                button.AddToClassList("speed-step");
                panel.Add(button);
                buttons[i] = button;
            }
            root.Add(panel);
            Set(index);
        }

        private void OnDisable()
        {
            panel?.RemoveFromHierarchy();
            panel = null;
            buttons = null;
            Apply(1);   // перезапуск сцены и выход из Play не оставляют игру ускоренной
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
                Set(index + 1);
            else if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
                Set(index - 1);
            else if (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame)
                Set(0);
        }

        /// Ступень скорости: 0 - x1, 1 - x2 ... 5 - x32
        public void Set(int step)
        {
            index = Mathf.Clamp(step, 0, Steps.Length - 1);
            Apply(Steps[index]);
            if (buttons == null)
                return;
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].EnableInClassList("selected", i == index);
        }

        public bool Contains(Vector2 screen)
        {
            if (panel?.panel == null)
                return false;
            screen.y = Screen.height - screen.y;
            return panel.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(panel.panel, screen));
        }

        private static void Apply(int multiplier)
        {
            Time.timeScale = multiplier;
            // Unity режет Time.deltaTime сверху maximumDeltaTime: на x32 при 30 fps кадр - 1.07 с игрового времени,
            // со стандартным пределом 1/3 с игра шла бы медленнее заказанного
            Time.maximumDeltaTime = Mathf.Max(DefaultMaxDelta, multiplier / 15f);
        }
    }
}
