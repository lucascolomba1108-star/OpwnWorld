using OpwnWorld.Sim;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal sealed class ImpactView
    {
        readonly Transform[] fragments = new Transform[22], fumes = new Transform[8];
        readonly Transform cushion;
        readonly bool burning;
        readonly float force;
        float elapsed;

        public ImpactView(Transform car, Emergency episode, float impact)
        {
            force = Mathf.Clamp01(impact / 11);
            burning = episode.fire;
            if (episode.airbag)
                cushion = Prims.Sphere(car,"Airbag",new V(-.33f,1.02f,.48f),V.one,MaterialCache.Hex("#ECE8DB")).transform;
            for (int i=0;i<fragments.Length;i++)
            {
                bool glass = i%3 == 0;
                fragments[i] = Prims.Cube(car,glass?"Vidro":"Faísca",V.zero,
                    glass?new V(.046f,.013f,.07f):new V(.018f,.018f,.17f),
                    MaterialCache.Hex(glass?"#B9E5EA":"#FFBC49")).transform;
            }
            if (force > .65f)
                for (int i=0;i<fumes.Length;i++)
                    fumes[i] = Prims.Sphere(car,"Capô",V.zero,V.one,MaterialCache.Hex(
                        burning && i%2==0?"#FF7621":i%3==0?"#535559":"#848787")).transform;
            Atmosphere.Active?.AccidentSound(false);
#if UNITY_ANDROID || UNITY_IOS
            if (force>.6f) Handheld.Vibrate();
#endif
        }

        public void Draw(Camera cam)
        {
            elapsed += Mathf.Min(.06f,Time.unscaledDeltaTime);
            float t = elapsed;
            cam.transform.localPosition += new V(Mathf.Sin(71*t),Mathf.Cos(55*t),0)*(.25f*force*Mathf.Exp(-5*t));
            if (cushion!=null) cushion.localScale = V.one*(.57f*Mathf.Clamp01(t*14)*Mathf.Clamp01(2-t));
            for (int i=0;i<fragments.Length;i++)
            {
                var piece = fragments[i];
                if (!piece.gameObject.activeSelf) continue;
                float y = .65f + (2+i%5*.52f)*t - 5*t*t;
                if (y < .03f) { piece.gameObject.SetActive(false); continue; }
                piece.localPosition = new V(-.34f+Mathf.Sin(i*2.4f)*t*5*force,y,1.8f+Mathf.Cos(i*2.4f)*t*2);
                piece.localRotation = Quaternion.Euler(480*t,i*137,0);
            }
            for (int i=0;i<fumes.Length && fumes[i]!=null;i++)
            {
                float f = (t*.74f+i*.125f)%1;
                bool flame = burning && i%2==0;
                fumes[i].localPosition = new V(-.33f+.22f*Mathf.Sin(i*5+f),.73f+f*(flame?.8f:1.9f),1.53f+f*.44f);
                fumes[i].localScale = new V(.38f,flame?.85f:.45f,.41f)*Mathf.Sin(f*Mathf.PI);
            }
        }
    }
}
