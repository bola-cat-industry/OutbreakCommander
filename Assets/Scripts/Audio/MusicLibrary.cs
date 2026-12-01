using System;

namespace OutbreakCommander.Audio
{
    /// <summary>
    /// Prozedurale Hintergrundmusik: mehrere kleine Stücke (je 8 Takte, nahtlos loopbar).
    /// Reine Berechnung ohne Unity-API (nur System.Math), damit sie in einem Hintergrund-Thread laufen kann.
    /// Schichten: Flächen-Akkorde, Bass, leiser Puls, Melodie mit Echo, optional Arpeggio.
    /// </summary>
    public static class MusicLibrary
    {
        public const int SampleRate = 32000;

        public sealed class TrackDef
        {
            public string Name;
            public float Bpm;
            /// <summary>Akkord je Takt (MIDI-Noten).</summary>
            public int[][] Chords;
            public int[] BassRoots;
            /// <summary>Melodie: (Takt, Achtel, MIDI-Note, Länge in Achteln).</summary>
            public int[,] Melody;
            /// <summary>Bass auf jedem Achtel statt jedem Viertel (treibender).</summary>
            public bool DrivingBass;
            /// <summary>Zusätzliches 16tel-Arpeggio aus den Akkordtönen.</summary>
            public bool Arpeggio;
            public float LeadGain = 0.13f;
            public float PadGain = 0.035f;
        }

        public static readonly TrackDef[] Tracks =
        {
            new TrackDef
            {
                Name = "Outbreak", Bpm = 96f,
                Chords = new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 52, 55, 59 }, new[] { 52, 56, 59 } },
                BassRoots = new[] { 45, 41, 48, 43, 45, 41, 40, 40 },
                Melody = new[,]
                {
                    { 0, 0, 69, 2 }, { 0, 2, 72, 1 }, { 0, 3, 76, 3 }, { 0, 6, 74, 2 },
                    { 1, 0, 72, 2 }, { 1, 2, 69, 2 }, { 1, 4, 65, 4 },
                    { 2, 0, 67, 2 }, { 2, 2, 72, 1 }, { 2, 3, 76, 3 }, { 2, 6, 79, 2 },
                    { 3, 0, 77, 2 }, { 3, 2, 76, 2 }, { 3, 4, 74, 4 },
                    { 4, 0, 69, 2 }, { 4, 2, 72, 1 }, { 4, 3, 76, 2 }, { 4, 5, 81, 3 },
                    { 5, 0, 79, 2 }, { 5, 2, 77, 2 }, { 5, 4, 76, 2 }, { 5, 6, 72, 2 },
                    { 6, 0, 71, 2 }, { 6, 2, 76, 2 }, { 6, 4, 79, 2 }, { 6, 6, 76, 2 },
                    { 7, 0, 68, 3 }, { 7, 3, 71, 1 }, { 7, 4, 76, 4 }
                }
            },
            new TrackDef
            {
                Name = "Quarantäne", Bpm = 84f, LeadGain = 0.11f, PadGain = 0.045f,
                // Dm – B♭ – F – C – Dm – B♭ – Gm – A
                Chords = new[] { new[] { 50, 53, 57 }, new[] { 50, 53, 58 }, new[] { 48, 53, 57 }, new[] { 48, 52, 55 }, new[] { 50, 53, 57 }, new[] { 50, 53, 58 }, new[] { 50, 55, 58 }, new[] { 49, 52, 57 } },
                BassRoots = new[] { 38, 34, 41, 36, 38, 34, 43, 45 },
                Melody = new[,]
                {
                    { 0, 0, 69, 4 }, { 0, 4, 74, 2 }, { 0, 6, 77, 2 },
                    { 1, 0, 74, 3 }, { 1, 3, 72, 1 }, { 1, 4, 70, 4 },
                    { 2, 0, 69, 2 }, { 2, 2, 72, 2 }, { 2, 4, 77, 4 },
                    { 3, 0, 76, 4 }, { 3, 4, 79, 2 }, { 3, 6, 76, 2 },
                    { 4, 0, 77, 3 }, { 4, 3, 76, 1 }, { 4, 4, 74, 4 },
                    { 5, 0, 77, 2 }, { 5, 2, 74, 2 }, { 5, 4, 70, 4 },
                    { 6, 0, 79, 2 }, { 6, 2, 82, 2 }, { 6, 4, 81, 2 }, { 6, 6, 79, 2 },
                    { 7, 0, 76, 3 }, { 7, 3, 73, 1 }, { 7, 4, 69, 4 }
                }
            },
            new TrackDef
            {
                Name = "Gegenangriff", Bpm = 118f, DrivingBass = true, LeadGain = 0.12f,
                // Em – C – G – D – Em – C – Am – H
                Chords = new[] { new[] { 52, 55, 59 }, new[] { 52, 55, 60 }, new[] { 50, 55, 59 }, new[] { 50, 54, 57 }, new[] { 52, 55, 59 }, new[] { 52, 55, 60 }, new[] { 52, 57, 60 }, new[] { 51, 54, 59 } },
                BassRoots = new[] { 40, 36, 43, 38, 40, 36, 45, 47 },
                Melody = new[,]
                {
                    { 0, 0, 71, 1 }, { 0, 1, 76, 1 }, { 0, 2, 79, 2 }, { 0, 4, 78, 1 }, { 0, 5, 76, 1 }, { 0, 6, 74, 2 },
                    { 1, 0, 76, 2 }, { 1, 2, 79, 1 }, { 1, 3, 81, 3 }, { 1, 6, 79, 2 },
                    { 2, 0, 83, 2 }, { 2, 2, 81, 1 }, { 2, 3, 79, 1 }, { 2, 4, 74, 4 },
                    { 3, 0, 78, 2 }, { 3, 2, 81, 2 }, { 3, 4, 78, 2 }, { 3, 6, 74, 2 },
                    { 4, 0, 76, 1 }, { 4, 1, 79, 1 }, { 4, 2, 83, 2 }, { 4, 4, 81, 1 }, { 4, 5, 79, 1 }, { 4, 6, 76, 2 },
                    { 5, 0, 79, 2 }, { 5, 2, 76, 2 }, { 5, 4, 72, 4 },
                    { 6, 0, 69, 2 }, { 6, 2, 72, 2 }, { 6, 4, 76, 2 }, { 6, 6, 81, 2 },
                    { 7, 0, 75, 3 }, { 7, 3, 78, 1 }, { 7, 4, 83, 4 }
                }
            },
            new TrackDef
            {
                Name = "Neo-Zentrum", Bpm = 104f, Arpeggio = true, LeadGain = 0.10f, PadGain = 0.03f,
                // Cm – A♭ – E♭ – B♭ – Cm – A♭ – Fm – G
                Chords = new[] { new[] { 48, 51, 55 }, new[] { 48, 51, 56 }, new[] { 46, 51, 55 }, new[] { 46, 50, 53 }, new[] { 48, 51, 55 }, new[] { 48, 51, 56 }, new[] { 48, 53, 56 }, new[] { 47, 50, 55 } },
                BassRoots = new[] { 36, 32, 39, 34, 36, 32, 41, 43 },
                Melody = new[,]
                {
                    { 0, 0, 79, 4 }, { 0, 4, 75, 4 },
                    { 1, 0, 72, 4 }, { 1, 4, 75, 4 },
                    { 2, 0, 70, 2 }, { 2, 2, 75, 2 }, { 2, 4, 79, 4 },
                    { 3, 0, 77, 4 }, { 3, 4, 74, 4 },
                    { 4, 0, 79, 2 }, { 4, 2, 80, 2 }, { 4, 4, 79, 2 }, { 4, 6, 75, 2 },
                    { 5, 0, 84, 4 }, { 5, 4, 80, 4 },
                    { 6, 0, 80, 2 }, { 6, 2, 79, 2 }, { 6, 4, 77, 4 },
                    { 7, 0, 74, 3 }, { 7, 3, 77, 1 }, { 7, 4, 79, 4 }
                }
            }
        };

        private static float MidiToHz(int midi) => 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);

        /// <summary>Erzeugt die Samples eines Stücks (mono, <see cref="SampleRate"/>), normalisiert auf -3 dB.</summary>
        public static float[] Render(TrackDef def)
        {
            float beat = 60f / def.Bpm;
            float bar = beat * 4f;
            float eighth = beat * 0.5f;
            int bars = def.Chords.Length;
            int total = (int)Math.Round(bar * bars * SampleRate);
            var data = new float[total];
            const float TwoPi = (float)(Math.PI * 2.0);

            // 1. Flächen-Akkorde
            for (int b = 0; b < bars; b++)
            {
                int start = (int)Math.Round(b * bar * SampleRate);
                int len = (int)Math.Round((bar + 0.6f) * SampleRate);
                foreach (int note in def.Chords[b])
                {
                    float hz = MidiToHz(note);
                    for (int i = 0; i < len; i++)
                    {
                        float t = (float)i / SampleRate;
                        float env = Clamp01(t / 0.45f) * Clamp01((len - i) / (0.9f * SampleRate));
                        float s = (float)(Math.Sin(TwoPi * hz * t) + 0.6 * Math.Sin(TwoPi * hz * 1.003f * t));
                        AddWrapped(data, start + i, s * env * def.PadGain);
                    }
                }
            }

            // 2. Bass
            for (int b = 0; b < bars; b++)
            {
                float hz = MidiToHz(def.BassRoots[b]);
                int steps = def.DrivingBass ? 8 : 4;
                float step = bar / steps;
                for (int q = 0; q < steps; q++)
                {
                    int start = (int)Math.Round((b * bar + q * step) * SampleRate);
                    float gain = q == 0 ? 0.20f : (def.DrivingBass ? 0.11f : 0.13f);
                    AddPluck(data, start, hz, step * 0.95f, gain, def.DrivingBass ? 0.10f : 0.18f);
                }
            }

            // 3. Leiser Puls auf 1 und 3
            for (int b = 0; b < bars; b++)
            {
                for (int q = 0; q < 4; q += 2)
                {
                    int start = (int)Math.Round((b * bar + q * beat) * SampleRate);
                    int len = (int)Math.Round(0.22f * SampleRate);
                    float phase = 0f;
                    for (int i = 0; i < len; i++)
                    {
                        float t = (float)i / len;
                        phase += TwoPi * (90f + (42f - 90f) * t) / SampleRate;
                        AddWrapped(data, start + i, (float)Math.Sin(phase) * (float)Math.Pow(1f - t, 2.5f) * 0.16f);
                    }
                }
            }

            // 4. Optionales Arpeggio (16tel aus den Akkordtönen, eine Oktave höher)
            if (def.Arpeggio)
            {
                float sixteenth = beat / 4f;
                for (int b = 0; b < bars; b++)
                {
                    var chord = def.Chords[b];
                    for (int k = 0; k < 16; k++)
                    {
                        int note = chord[k % chord.Length] + 12 + ((k / chord.Length) % 2 == 1 ? 12 : 0);
                        int start = (int)Math.Round((b * bar + k * sixteenth) * SampleRate);
                        AddPluck(data, start, MidiToHz(note), sixteenth * 0.9f, 0.035f, 0.06f);
                    }
                }
            }

            // 5. Melodie mit Echo
            var lead = new float[total];
            for (int n = 0; n < def.Melody.GetLength(0); n++)
            {
                float when = def.Melody[n, 0] * bar + def.Melody[n, 1] * eighth;
                float dur = def.Melody[n, 3] * eighth;
                int start = (int)Math.Round(when * SampleRate);
                float hz = MidiToHz(def.Melody[n, 2]);
                int len = (int)Math.Round((dur + 0.25f) * SampleRate);
                int holdEnd = (int)Math.Round(dur * SampleRate);
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / SampleRate;
                    float attack = Clamp01(t / 0.012f);
                    float decay = 0.55f + 0.45f * (float)Math.Exp(-t * 6f);
                    float release = i < holdEnd ? 1f : (float)Math.Exp(-(i - holdEnd) / (0.07f * SampleRate));
                    float ph = TwoPi * hz * t;
                    float s = (float)(Math.Sin(ph) - Math.Sin(3f * ph) / 9f + Math.Sin(5f * ph) / 25f);
                    AddWrapped(lead, start + i, s * attack * decay * release * def.LeadGain);
                }
            }
            int delay = (int)Math.Round(eighth * 3f * SampleRate);
            for (int i = 0; i < total; i++)
                lead[(i + delay) % total] += lead[i] * 0.28f;
            for (int i = 0; i < total; i++) data[i] += lead[i];

            float peak = 0.0001f;
            for (int i = 0; i < total; i++) peak = Math.Max(peak, Math.Abs(data[i]));
            float norm = 0.7f / peak;
            for (int i = 0; i < total; i++) data[i] *= norm;
            return data;
        }

        private static void AddPluck(float[] buf, int start, float hz, float dur, float gain, float decayTime)
        {
            int len = (int)Math.Round(dur * SampleRate);
            const float TwoPi = (float)(Math.PI * 2.0);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Clamp01(t / 0.006f) * (float)Math.Exp(-t / decayTime) * Clamp01((len - i) / (0.02f * SampleRate));
                float ph = TwoPi * hz * t;
                AddWrapped(buf, start + i, (float)(Math.Sin(ph) + 0.25 * Math.Sin(2f * ph)) * env * gain);
            }
        }

        private static void AddWrapped(float[] buf, int index, float value) => buf[index % buf.Length] += value;

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
