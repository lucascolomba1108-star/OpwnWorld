using System;

namespace OpwnWorld.Sim
{
    // Metres and seconds. The car faces +Z. Keep relative travel below 25 cm
    // per substep, including during lane changes on a slow device.
    public sealed class RoadRun
    {
        public const float Lane = 3.3f, Finish = 180;
        public const int Count = 6;
        readonly int offset;
        public RoadRun(int trips) { offset = trips % 3; }
        public float X { get; private set; }
        public float Z { get; private set; }
        public float Speed { get; private set; } = 10;
        public float Impact { get; private set; }
        public int Target { get; private set; }
        public bool Crashed => Impact > 0;
        public bool Arrived => Z >= Finish && !Crashed;
        public bool Brake;
        float elapsed;
        public float CarX(int i) => ((i * 2 + offset + 1) % 3 - 1) * Lane;
        public float CarZ(int i) => 24 + i * 21 + elapsed * 4;
        public void Steer(int direction) => Target = Math.Max(-1, Math.Min(1, Target + Math.Sign(direction)));

        public void Step(float seconds)
        {
            while (seconds > 0 && !Crashed && !Arrived)
            {
                float dt = Math.Min(seconds, .016f);
                seconds -= dt;
                elapsed += dt;
                Speed = Brake ? Math.Max(6, Speed - dt * 14) : Math.Min(15, Speed + dt * 5);
                Z += Speed * dt;
                float dx = Target * Lane - X;
                X += Math.Sign(dx) * Math.Min(Math.Abs(dx), dt * 5);
                for (int i = 0; i < Count; i++)
                {
                    if (Math.Abs(CarX(i) - X) >= 1.73f || Math.Abs(CarZ(i) - Z) >= 3.90f) continue;
                    Impact = Speed - 4 + (Math.Abs(dx) > .01f ? 1 : 0);
                    Speed = 0;
                    break;
                }
            }
        }
    }
}
