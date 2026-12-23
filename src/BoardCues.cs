using System;

namespace KrumitAccess
{
    internal enum Edge { None, Left, Right, Top, Bottom }

    internal static class BoardCues
    {
        public const int SampleRate = 48000;
        public const int NoteFrames = SampleRate * 50 / 1000;
        public const int GapFrames = SampleRate * 10 / 1000;
        // High, middle and low rows. A smaller pitch step across each row
        // keeps the direction of a horizontal wrap audible in mono.
        static readonly int[] pitches = { 880, 990, 1100, 550, 620, 700, 294, 330, 370 };

        public static bool OppositeEdges(int from, int to) =>
            Math.Abs(from % 3 - to % 3) == 2 || Math.Abs(from / 3 - to / 3) == 2;

        // A jump between sparse targets need not be a wrap. Check direction too.
        public static Edge Crossed(int from, int to, int dx, int dy)
        {
            if (from < 0 || from > 8 || to < 0 || to > 8 || from == to) return Edge.None;
            if (dx < 0 && from % 3 == 0 && to % 3 == 2) return Edge.Left;
            if (dx > 0 && from % 3 == 2 && to % 3 == 0) return Edge.Right;
            if (dy < 0 && from / 3 == 0 && to / 3 == 2) return Edge.Top;
            if (dy > 0 && from / 3 == 2 && to / 3 == 0) return Edge.Bottom;
            return Edge.None;
        }

        // Both notes are part of one stereo PCM16 sample. The audio mixer
        // handles their spacing independently of frame rate and subsequent input.
        public static byte[] Pair(int from, int to)
        {
            var pcm = new byte[(2 * NoteFrames + GapFrames) * 4];
            WriteNote(pcm, 0, from);
            WriteNote(pcm, NoteFrames + GapFrames, to);
            return pcm;
        }

        static void WriteNote(byte[] pcm, int start, int cell)
        {
            int hz = pitches[cell], column = cell % 3;
            double left = column == 2 ? 0.12 : column == 0 ? 1 : 0.7;
            double right = column == 0 ? 0.12 : column == 2 ? 1 : 0.7;
            for (int i = 0; i < NoteFrames; i++)
            {
                // Short attack and release avoid clicks at the sample boundaries.
                double envelope = Math.Min(1, Math.Min(i / 192.0, (NoteFrames - 1 - i) / 576.0));
                double sample = 4600 * envelope * Math.Sin(2 * Math.PI * hz * i / SampleRate);
                short l = (short)(left * sample), r = (short)(right * sample);
                int offset = 4 * (start + i);
                pcm[offset] = (byte)l;
                pcm[offset+1] = (byte)(l >> 8);
                pcm[offset+2] = (byte)r;
                pcm[offset+3] = (byte)(r >> 8);
            }
        }
    }
}
