using System;

namespace OpwnWorld.Game
{
    // Four original bars at 120 bpm. A single mono buffer is shared across decisions.
    internal static class ConcertTrack
    {
        public const int Rate=22050;
        public static float[] Render()
        {
            var notes=new[]{64,67,71,74,72,67,64,62,60,64,67,71,69,67,64,60,
                            65,69,72,76,74,72,69,65,67,71,74,79,76,74,71,67};
            var bass=new[]{45,41,38,43};
            var rng=new Random(21);
            var samples=new float[8*Rate];
            for(int n=0;n<notes.Length;n++)
            {
                double pitch=2*Math.PI*440*Math.Pow(2,(notes[n]-69)/12.0);
                double root=2*Math.PI*440*Math.Pow(2,(bass[n/8]-69)/12.0);
                int start=n*Rate/4, end=(n+1)*Rate/4;
                for(int i=start;i<end;i++)
                {
                    double t=(i-start)/(double)Rate, noise=rng.NextDouble()*2-1;
                    double env=Math.Min(1,Math.Min(t,.25-t)*300);
                    double key=(Math.Sin(pitch*t)+.26*Math.Sin(pitch*t*2))*Math.Exp(-10*t);
                    double drum=(n%4)==0?Math.Sin(340*t+16*(1-Math.Exp(-40*t)))*Math.Exp(-17*t):
                        (n%4)==2?.52*noise*Math.Exp(-24*t):.21*noise*Math.Exp(-60*t);
                    samples[i]=(float)(env*(.25*key+.19*Math.Sin(root*t)*Math.Exp(-6*t)+.34*drum));
                }
            }
            return samples;
        }
    }
}
