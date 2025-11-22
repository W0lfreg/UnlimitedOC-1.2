using System;
using System.Windows.Threading;

namespace UnlimitedOC
{
    public enum ControllerType
    {
        Auto,
        Xbox,
        PlayStation,
        Switch
    }

    public class ControllerManager
    {
        private static readonly Lazy<ControllerManager> _instance =
            new Lazy<ControllerManager>(() => new ControllerManager());

        private readonly TimeSpan _navRepeatDelay = TimeSpan.FromMilliseconds(170);

        private DateTime _lastHorizontalNavTime = DateTime.MinValue;
        private DateTime _lastVerticalNavTime = DateTime.MinValue;

        public static ControllerManager Instance => _instance.Value;

        public ControllerType ControllerType { get; private set; } = ControllerType.Auto;
        public bool Enabled { get; private set; } = true;

        private readonly DispatcherTimer _timer;
        private GamepadButtons _prevButtons = GamepadButtons.None;

        public event Action? NavigateUp;
        public event Action? NavigateDown;
        public event Action? NavigateLeft;
        public event Action? NavigateRight;

        public event Action? Confirm;
        public event Action? Back;

        public event Action? SpecialX;
        public event Action? SpecialY;

        private ControllerManager()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(80)
            };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }
        private void FireHorizontal(int dir)
        {
            var now = DateTime.UtcNow;
            if (now - _lastHorizontalNavTime < _navRepeatDelay)
                return;

            _lastHorizontalNavTime = now;

            if (dir < 0)
                NavigateLeft?.Invoke();
            else
                NavigateRight?.Invoke();
        }

        private void FireVertical(int dir)
        {
            var now = DateTime.UtcNow;
            if (now - _lastVerticalNavTime < _navRepeatDelay)
                return;

            _lastVerticalNavTime = now;

            if (dir < 0)
                NavigateUp?.Invoke();
            else
                NavigateDown?.Invoke();
        }
        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            if (!enabled)
                _prevButtons = GamepadButtons.None;
        }

        public void SetControllerType(ControllerType type)
        {
            ControllerType = type;
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (!Enabled)
                return;

            var state = GamepadInput.GetState(0);
            if (!state.IsConnected)
            {
                _prevButtons = GamepadButtons.None;
                return;
            }

            var buttons = state.Buttons;
            var pressed = buttons & ~_prevButtons;

            // --- ÊÐÅÑÒÎÂÈÍÀ ---
            if (pressed.HasFlag(GamepadButtons.DPadUp))
                FireVertical(-1);
            if (pressed.HasFlag(GamepadButtons.DPadDown))
                FireVertical(1);
            if (pressed.HasFlag(GamepadButtons.DPadLeft))
                FireHorizontal(-1);
            if (pressed.HasFlag(GamepadButtons.DPadRight))
                FireHorizontal(1);


            // --- A / B / X / Y ---
            if (pressed.HasFlag(GamepadButtons.A))
                Confirm?.Invoke();
            if (pressed.HasFlag(GamepadButtons.B))
                Back?.Invoke();
            if (pressed.HasFlag(GamepadButtons.X))
                SpecialX?.Invoke();
            if (pressed.HasFlag(GamepadButtons.Y))
                SpecialY?.Invoke();

            // --- ËÅÂÛÉ ÑÒÈÊ ---
            const int DEADZONE = 8000;

            int lx = state.ThumbLX;
            int ly = state.ThumbLY;

            if (Math.Abs(lx) > DEADZONE)
            {
                if (lx > 0)
                    FireHorizontal(1);   // âïðàâî
                else
                    FireHorizontal(-1);  // âëåâî
            }

            if (Math.Abs(ly) > DEADZONE)
            {
                if (ly > 0)
                    FireVertical(-1);     // âíèç
                else
                    FireVertical(1);    // ââåðõ
            }


            _prevButtons = buttons;
        }
    }
}
