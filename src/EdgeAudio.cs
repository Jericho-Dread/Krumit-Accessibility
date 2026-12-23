using System;
using System.Runtime.InteropServices;
using FMODUnity;

namespace KrumitAccess
{
    public sealed partial class Plugin
    {
        readonly FMOD.Sound[] cues = new FMOD.Sound[9 * 9];
        bool cuesPrepared, cuesFailed, cuesEnabled = true;
        bool wrapBoard;

        bool TryBoardMove(int from, int dx, int dy, out int next)
        {
            next = Words.Move(from, dx, dy, wrapBoard);
            if (next == from)
            {
                if (dx != 0 || dy != 0) PlayWall();
                return false;
            }
            if (wrapBoard) PlayEdge(from, next, dx, dy);
            return true;
        }

        void PlayWall()
        {
            if (!cuesEnabled) return;
            // Use the same event as ErrorMessageView without posting an error
            // or interrupting the description of the tile under the cursor.
            try { RuntimeManager.PlayOneShot(Sounds.ERROR); }
            catch (Exception ex) { Report(ex); }
        }

        void PrepareCues()
        {
            if (cuesPrepared || cuesFailed) return;
            try
            {
                if (!RuntimeManager.IsInitialized) return;
                var mixer = RuntimeManager.LowlevelSystem;
                int count = 0;
                for (int i = 0; i < cues.Length; i++)
                {
                    int from = i / 9, to = i % 9;
                    if (!BoardCues.OppositeEdges(from, to)) continue;
                    byte[] data = BoardCues.Pair(from, to);
                    var format = new FMOD.CREATESOUNDEXINFO {
                        cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)),
                        length = (uint)data.Length, numchannels = 2,
                        defaultfrequency = BoardCues.SampleRate, format = FMOD.SOUND_FORMAT.PCM16
                    };
                    // OPENMEMORY copies the samples before returning.
                    var result = mixer.createSound(data, FMOD.MODE.OPENMEMORY | FMOD.MODE.OPENRAW |
                        FMOD.MODE.CREATESAMPLE | FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, ref format, out cues[i]);
                    if (result != FMOD.RESULT.OK) throw new InvalidOperationException(result.ToString());
                    count++;
                }
                cuesPrepared = true;
                Logger.LogInfo($"Board edge sounds ready: {count} two-note stereo cues");
            }
            catch (Exception ex)
            {
                cuesFailed = true;
                Logger.LogWarning("Board sounds unavailable: " + ex.Message);
                ReleaseCues();
            }
        }

        void PlayEdge(int from, int to, int dx, int dy)
        {
            if (!cuesPrepared || !cuesEnabled) return;
            if (BoardCues.Crossed(from, to, dx, dy) == Edge.None) return;
            try
            {
                var result = RuntimeManager.LowlevelSystem.playSound(cues[from * 9 + to], default, false, out _);
                if (result != FMOD.RESULT.OK) throw new InvalidOperationException(result.ToString());
            }
            catch (Exception ex) { Report(ex); }
        }

        void ReleaseCues()
        {
            cuesPrepared = false;
            try
            {
                if (!RuntimeManager.IsInitialized) return;
                for (int i = 0; i < cues.Length; i++)
                    if (cues[i].hasHandle())
                    {
                        cues[i].release();
                        cues[i].clearHandle();
                    }
            }
            catch (Exception ex) { Logger.LogWarning(ex.Message); }
        }
    }
}
