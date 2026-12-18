using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    // Weather follows simulated time. Short blends, sound and rain use real time even during a clock jump.
    public sealed class Atmosphere : MonoBehaviour
    {
        const string SoundKey = "OpwnWorld.sound";
        static readonly string[] Modes = { "Automático", "Sol", "Chuva", "Névoa" };
        GameController game;
        ParticleSystem drops;
        AudioSource bed, landscape, shower, effects, concert, machine;
        AudioClip tractor,pump,impact,siren;
        AudioClip step, tap, knock, swish, pluck, chime;
        int mode;
        float rain, mist, wet, nextStep;
        bool muted;
        public string WeatherLabel => "Clima • " + Modes[mode];
        public string SoundLabel => muted ? "Som desligado" : "Som ligado";
        public float Clouds => Mathf.Max(rain, mist * .55f);
        public static Atmosphere Active { get; private set; }

        public void Init(GameController owner)
        {
            game = owner;
            Active = this;
            muted = PlayerPrefs.GetInt(SoundKey, 1) == 0;
            effects = gameObject.AddComponent<AudioSource>();
            knock = Synthesize("Impacto", .24f, 4);
            swish = Synthesize("Atrito", .42f, 5);
            pluck = Synthesize("Corda", .62f, 6);
            chime = Synthesize("Louça", .28f, 7);
            step = Synthesize("Passo", .14f, 0);
            tap = Synthesize("Toque", .08f, 1);
            bed = Loop(Synthesize("Cidade", 6f, 2));
            landscape = Loop(Synthesize("Ondas", 8f, 8));
            shower = Loop(Synthesize("Chuva", 4f, 3));
        }

        public void AccidentSound(bool rescue)
        {
            if (muted) return;
            if (rescue && siren == null) siren = Synthesize("Sirene", 2.2f, 12);
            if (!rescue && impact == null) impact = Synthesize("Colisão", 1.1f, 11);
            effects.PlayOneShot(rescue ? siren : impact, rescue ? .32f : .85f);
        }

        public void Cycle() => mode = (mode + 1) % Modes.Length;

        public void Toggle()
        {
            muted = !muted;
            if(concert!=null) concert.mute=muted;
            if(machine!=null) machine.mute=muted;
            PlayerPrefs.SetInt(SoundKey, muted ? 0 : 1);
            PlayerPrefs.Save();
            if (muted) { bed.volume = landscape.volume = shower.volume = 0; effects.Stop(); }
        }

        public void SetConcert(bool playing)
        {
            if(playing && concert==null)
            {
                var data=ConcertTrack.Render();
                var clip=AudioClip.Create("Palco",data.Length,1,ConcertTrack.Rate,false);
                clip.SetData(data,0);
                concert=Loop(clip);
                concert.volume=.38f;
                concert.mute=muted;
            }
            if(concert==null) return;
            if(!playing) concert.Stop();
            else if(!concert.isPlaying) concert.Play();
        }

        public void Click()
        {
            if (!muted) effects.PlayOneShot(tap, .26f);
        }

        AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.volume = 0;
            source.clip = clip;
            source.loop = true;
            source.Play();
            return source;
        }

        // Generated once, mono, no streaming assets or per-frame sample allocation.
        static AudioClip Synthesize(string name, float seconds, int kind)
        {
            const int rate = 22050;
            var random = new System.Random(310 + kind);
            var data = new float[(int)(seconds * rate)];
            float low = 0, mid = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += (noise - low) * .024f;
                mid += (noise - mid) * .29f;
                float sample;
                if (kind == 0) sample = (mid * .4f + .46f * Mathf.Sin(615 * t)) * Mathf.Exp(-31 * t);
                else if (kind == 1) sample = .52f * Mathf.Sin(4272 * t) * Mathf.Exp(-55 * t);
                else if (kind == 2)
                {
                    // Distant engine wash and a short pair of bird calls.
                    float passing = Mathf.Sin(Mathf.PI * t / seconds);
                    float chirp = (t - 1f) % .32f;
                    sample = low * (.55f + passing) + mid * .09f * passing;
                    if (t > 1 && t < 1.64f && chirp < .16f)
                        sample += .058f * Mathf.Sin(chirp * (12400 + 20100 * chirp)) * Mathf.Sin(chirp * 19.635f);
                }
                else if(kind==8)
                {
                    float swell=.5f+.5f*Mathf.Sin(t*Mathf.PI*.5f);
                    sample=low*.82f+mid*(.09f+.34f*swell*swell)+noise*.04f*swell;
                }
                else if(kind==9 || kind==10)
                {
                    float phase=2*Mathf.PI*(kind==9?33:54)*t;
                    float stroke=.5f+.5f*Mathf.Cos(phase*(kind==9?.3333333f:.0555556f));
                    sample=(.27f*Mathf.Sin(phase)+.14f*Mathf.Sin(phase*2)+.065f*Mathf.Sin(phase*5)+.16f*mid)*(.58f+.42f*stroke);
                }
                else if (kind == 11)
                    sample = (.65f*mid + .55f*Mathf.Sin(352*t))*Mathf.Exp(-10*t)
                        + (.3f*noise+.13f*Mathf.Sin(14251*t))*Mathf.Exp(-4*t)*Mathf.Abs(Mathf.Sin(73*t));
                else if (kind == 12) sample = Mathf.Sin(4090*t + 148*Mathf.Sin(6*t)) * Mathf.Clamp01(2.2f-t);
                else if (kind == 4) sample = (.72f*Mathf.Sin((760-850*t)*t) + .26f*noise)*Mathf.Exp(-24*t);
                else if (kind == 5) sample = (mid*.54f + low*.32f)*Mathf.Sin(t*7.48f);
                else if (kind == 6) sample = (.35f*Mathf.Sin(1382*t)+.18f*Mathf.Sin(2073*t)+.16f*Mathf.Sin(2764*t))*Mathf.Exp(-6*t);
                else if (kind == 7) sample = (.24f*Mathf.Sin(8380*t)+.17f*Mathf.Sin(12350*t))*Mathf.Exp(-18*t);
                else sample = noise * .22f + mid * .47f + low * .38f;
                data[i] = sample * Mathf.Clamp01(Mathf.Min(t, seconds - t) * 500);
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void FarmMotor(bool on,bool milking=false)
        {
            if(!on)
            {
                if(machine!=null && machine.isPlaying) machine.Stop();
                return;
            }
            if(machine==null)
            {
                machine=gameObject.AddComponent<AudioSource>();
                machine.loop=true;
                machine.volume=.34f;
            }
            if(milking && pump==null) pump=Synthesize("Ordenhadeira",2,10);
            if(!milking && tractor==null) tractor=Synthesize("Motor diesel",2,9);
            var clip=milking?pump:tractor;
            if(machine.clip==clip && machine.isPlaying) return;
            machine.clip=clip;
            machine.mute=muted;
            machine.Play();
        }

        public float ActionSound(CharacterPose pose)
        {
            AudioClip clip;
            float interval;
            switch (pose)
            {
                case CharacterPose.FreeThrow: clip=knock; interval=Mathf.PI*.5f; break;
                case CharacterPose.Ride: clip=step; interval=.314f; break;
                case CharacterPose.Snowshoe: clip=step; interval=.655f; break;
                case CharacterPose.Stitch: clip=tap; interval=.52f; break;
                case CharacterPose.Refuel: clip=knock; interval=2.4f; break;
                case CharacterPose.Sled: case CharacterPose.Surf: case CharacterPose.Paint:
                case CharacterPose.Feed: case CharacterPose.Bag: case CharacterPose.Reap:
                case CharacterPose.Sow: case CharacterPose.Water: case CharacterPose.Curd:
                    clip=swish; interval=.985f; break;
                case CharacterPose.Haul: clip=step; interval=.57f; break;
                case CharacterPose.Kick: clip = knock; interval = 2; break;
                case CharacterPose.Bounce: clip = knock; interval = Mathf.PI*.5f; break;
                case CharacterPose.Volley: clip = knock; interval = 1.55f; break;
                case CharacterPose.Stamp: case CharacterPose.Adjust: case CharacterPose.Clap:
                case CharacterPose.Fix: clip = knock; interval = .785f; break;
                case CharacterPose.Prune: case CharacterPose.Roller: case CharacterPose.Brush:
                case CharacterPose.Sweep: case CharacterPose.Wash: case CharacterPose.Tidy:
                case CharacterPose.Read: case CharacterPose.Fold: case CharacterPose.Swim:
                    clip = swish; interval = .84f; break;
                case CharacterPose.Drums: clip=knock; interval=Mathf.PI/8; break;
                case CharacterPose.Piano: clip=chime; interval=.39f; break;
                case CharacterPose.Sing: clip=pluck; interval=.78f; break;
                case CharacterPose.Guitar: case CharacterPose.Dance: clip = pluck; interval = .47f; break;
                case CharacterPose.Pour: case CharacterPose.Scan: case CharacterPose.Cook: case CharacterPose.Eat: case CharacterPose.Serve: case CharacterPose.Drink:
                    clip = chime; interval = 1.57f; break;
                case CharacterPose.Trim: case CharacterPose.WorkAtDesk: case CharacterPose.Write: case CharacterPose.Phone:
                    clip = tap; interval = .19f; break;
                case CharacterPose.Photograph: case CharacterPose.Reach: clip = knock; interval = 1.18f; break;
                case CharacterPose.Measure: case CharacterPose.Knead: case CharacterPose.Petition:
                case CharacterPose.Carry: case CharacterPose.Cycle: clip=swish; interval=.84f; break;
                case CharacterPose.TestTube: case CharacterPose.Clinic: clip=chime; interval=1.9f; break;
                case CharacterPose.Shot: case CharacterPose.Pass: case CharacterPose.Strike:
                case CharacterPose.Spike: clip=knock; interval=1.4f; break;
                case CharacterPose.Run: clip=step; interval=.29f; break;
                case CharacterPose.Walk: case CharacterPose.Exercise: clip = step; interval = .48f; break;
                default: return 10;
            }
            if (!muted) effects.PlayOneShot(clip, .22f);
            return interval;
        }

        void MakeRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            drops = go.AddComponent<ParticleSystem>();
            drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = drops.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 14;
            main.startLifetime = .84f;
            main.startSize = .024f;
            main.maxParticles = 1100;
            var shape = drops.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32,32,.25f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .026f;
            renderer.lengthScale = 1;
            renderer.sharedMaterial = MaterialCache.GetTransparent(new Color(.78f,.88f,1,.46f));
        }

        void Update()
        {
            if (game.Sim == null || game.Player == null) return;
            float dt = Time.unscaledDeltaTime;
            int minute = GameCalendar.MinuteOfDay(game.Sim.Now);
            long slot = game.Sim.Today * 6 + minute / 240;
            int roll = FarmLogistics.WeatherRoll(slot);
            int weather = mode != 0 ? mode : roll < 22 && !CharacterSpec.ColdWeather ? 2 : roll < 36 ? 3 : 1;
            bool indoors = game.Rig.Indoor;
            rain = Mathf.MoveTowards(rain, weather == 2 ? 1 : 0, dt * .45f);
            mist = Mathf.MoveTowards(mist, weather == 3 ? 1 : 0, dt * .32f);
            wet = Mathf.MoveTowards(wet, weather == 2 ? 1 : 0, dt * (weather == 2 ? .2f : .035f));
            MaterialCache.SetWetness(wet);
            if (game.Traffic != null) game.Traffic.Wetness = wet;
            RenderSettings.fog = !indoors && Clouds > .01f;
            if (RenderSettings.fog)
            {
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = game.Rig.Cam.backgroundColor;
                RenderSettings.fogStartDistance = IsoCameraRig.CameraDistance - 5;
                RenderSettings.fogEndDistance = IsoCameraRig.CameraDistance + Mathf.Lerp(160, 20, Mathf.Max(mist, rain * .74f));
            }
            if (!indoors && rain > .01f)
            {
                if (drops == null) MakeRain();
                drops.transform.position = game.Player.transform.position + Vector3.up * 11.6f;
                var emission = drops.emission;
                emission.rateOverTime = (GraphicsQuality.Tier == QualityTier.Low ? 380 : 1200) * rain;
                if (!drops.isPlaying) drops.Play();
            }
            else if (drops != null && drops.isPlaying) drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (muted) return;
            bed.volume = (indoors ? .035f : .21f) * (1 - .68f * rain) * (minute < 330 || minute > 1170 ? .28f : 1);
            string district=game.Sim.travel.District;
            landscape.pitch=district=="neve"?.52f:district=="campo"?1.28f:1f;
            landscape.volume=(indoors?.2f:1f)*(district=="praia"?.31f:district=="neve"?.2f:district=="campo"?.08f:0);
            if(district!="cidade") bed.volume*=district=="campo"?.76f:.16f;
            shower.volume = rain * (indoors ? .08f : .25f);
            if (game.Player.IsMoving && Time.unscaledTime > nextStep)
            {
                nextStep = Time.unscaledTime + .34f;
                effects.PlayOneShot(step, indoors ? .27f : .19f);
            }
        }

        void OnDestroy()
        {
            if (Active != this) return;
            Active = null;
            if(concert!=null) Destroy(concert.clip);
            if (bed != null) Destroy(bed.clip);
            if (shower != null) Destroy(shower.clip);
            Destroy(impact); Destroy(siren);
            Destroy(knock); Destroy(swish); Destroy(pluck); Destroy(chime);
            Destroy(step);
            Destroy(tap);
            RenderSettings.fog = false;
            MaterialCache.SetWetness(0);
        }
    }
}
