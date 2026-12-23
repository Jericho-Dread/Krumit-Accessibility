using System.Collections.Generic;

namespace KrumitAccess
{
    // Unity reports key-up to the screen visible on release, even when key-down
    // already completed an action and popped the original screen.
    internal sealed class ChoiceInput
    {
        int held;
        public void Claim(int pressed) => held |= pressed;
        public bool Owns(int released) => (held & released) != 0;
        public bool Swallow(int pressed, int released)
        {
            held &= ~pressed; // Recover from a missed key-up while unfocused.
            bool handled = Owns(released);
            held &= ~released;
            return handled;
        }

        public static bool CanConfirm(int selection, int announced, int count, bool ready) =>
            ready && selection >= 0 && selection < count && selection == announced;

        // Only a still-valid, previously focused object may be confirmed.
        public static int Step<T>(List<T> options, T focus, int delta, bool wrap, out bool retained) where T : class
        {
            int i = options.FindIndex(option => ReferenceEquals(option, focus));
            retained = i >= 0;
            if (options.Count == 0) return -1;
            if (!retained) return 0;
            if (!wrap && (i + delta < 0 || i + delta >= options.Count)) return i;
            return Words.Wrap(i, delta, options.Count);
        }
    }
}
