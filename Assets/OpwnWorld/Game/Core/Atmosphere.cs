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
        AudioSource bed, shower, effects;
        AudioClip step, tap;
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
            step = Synthesize("Passo", .14f, 0);
            tap = Synthesize("Toque", .08f, 1);
            bed = Loop(Synthesize("Cidade", 6f, 2));
            shower = Loop(Synthesize("Chuva", 4f, 3));
        }

        public void Cycle() => mode = (mode + 1) % Modes.Length;

        public void Toggle()
        {
            muted = !muted;
            PlayerPrefs.SetInt(SoundKey, muted ? 0 : 1);
            PlayerPrefs.Save();
            if (muted) { bed.volume = shower.volume = 0; effects.Stop(); }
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
                else sample = noise * .22f + mid * .47f + low * .38f;
                data[i] = sample * Mathf.Clamp01(Mathf.Min(t, seconds - t) * 500);
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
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
            int roll = (int)((slot * 37 + slot / 5 * 19 + 17) % 100);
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
            if (bed != null) Destroy(bed.clip);
            if (shower != null) Destroy(shower.clip);
            Destroy(step);
            Destroy(tap);
            RenderSettings.fog = false;
            MaterialCache.SetWetness(0);
        }
    }
}
