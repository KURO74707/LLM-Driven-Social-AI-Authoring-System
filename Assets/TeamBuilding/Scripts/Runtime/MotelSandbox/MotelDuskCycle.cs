using System.Collections.Generic;
using UnityEngine;

namespace MotelSandbox
{
    /// <summary>
    /// The motel evening, from late-afternoon dusk to full night. Progress runs 0 -> 1 over <see cref="eveningLength"/>
    /// seconds: the sun sinks below the horizon in the west, the sky and ambient light cool down, the moon fades in,
    /// and the street, office and porch lights switch on. Progress 1 is the moment the concrete pour is finished,
    /// so the pour (when it exists) should call <see cref="FinishPour"/>; until then the timer alone gets there.
    /// Scrub <see cref="progress"/> in the Inspector to preview any time of the evening, in or out of Play Mode.
    /// </summary>
    [ExecuteAlways]
    public sealed class MotelDuskCycle : MonoBehaviour
    {
        [Header("Time")]
        [Tooltip("0 = start of the evening (sun low), 1 = pour finished, full night.")]
        [Range(0f, 1f)] public float progress;
        [Tooltip("Real seconds from start to full night if nothing finishes the pour early. 1200 = 20 minutes.")]
        [Min(1f)] public float eveningLength = 1200f;
        [Tooltip("Advance the evening by itself in Play Mode.")]
        public bool runClock = true;
        [Tooltip("Multiplies the clock speed, for testing.")]
        [Min(0f)] public float clockSpeed = 1f;

        [Header("Sun")]
        public Light sun;
        [Tooltip("Sun height above the horizon at progress 0 and 1, in degrees.")]
        public float startElevation = 16f;
        public float endElevation = -14f;
        [Tooltip("Compass direction of the sun. -90 = west.")]
        public float sunAzimuth = -110f;
        public Gradient sunColor;
        public AnimationCurve sunIntensity = new(new Keyframe(0, 1.3f), new Keyframe(.55f, .5f), new Keyframe(.75f, 0f), new Keyframe(1, 0f));

        [Header("Moon")]
        public Light moon;
        public AnimationCurve moonIntensity = new(new Keyframe(0, 0f), new Keyframe(.6f, 0f), new Keyframe(1, .4f));

        [Header("Sky and ambient")]
        [Tooltip("A Skybox/Procedural material. Its tint, thickness and exposure follow the evening.")]
        public Material sky;
        public Gradient skyTint;
        public Gradient groundColor;
        public AnimationCurve skyExposure = new(new Keyframe(0, 1.25f), new Keyframe(.7f, .45f), new Keyframe(1, .12f));
        public AnimationCurve atmosphereThickness = new(new Keyframe(0, 1.6f), new Keyframe(.6f, 2.2f), new Keyframe(1, .8f));
        public Gradient ambientSky;
        public Gradient ambientEquator;
        public Gradient ambientGround;

        [Header("Night lights")]
        [Tooltip("Lights that switch on as it gets dark (street lamps, office, porches). Their scene intensity is the full-night value.")]
        public List<Light> nightLights = new();
        [Tooltip("Progress where the night lights start and finish fading in.")]
        public Vector2 lightsOnRange = new(.45f, .75f);
        [SerializeField, HideInInspector] private List<float> nightLightFullIntensity = new();

        public bool IsNight => progress >= 1f;

        /// <summary>Called by the concrete pour when it is done: jumps to full night.</summary>
        public void FinishPour() => progress = 1f;

        private void Reset() => ApplyDefaults();

        /// <summary>Default dusk palette. Called by the blockout builder and by Reset in the Inspector.</summary>
        public void ApplyDefaults()
        {
            sunColor = Make((0f, new Color(1f, .78f, .52f)), (.45f, new Color(1f, .55f, .30f)), (.7f, new Color(.95f, .35f, .28f)), (1f, new Color(.5f, .3f, .4f)));
            skyTint = Make((0f, new Color(.62f, .55f, .62f)), (.5f, new Color(.55f, .38f, .50f)), (1f, new Color(.16f, .17f, .32f)));
            groundColor = Make((0f, new Color(.42f, .36f, .34f)), (.6f, new Color(.25f, .19f, .22f)), (1f, new Color(.05f, .05f, .08f)));
            ambientSky = Make((0f, new Color(.62f, .52f, .52f)), (.5f, new Color(.45f, .34f, .42f)), (1f, new Color(.14f, .15f, .26f)));
            ambientEquator = Make((0f, new Color(.55f, .42f, .36f)), (.5f, new Color(.40f, .27f, .28f)), (1f, new Color(.11f, .10f, .17f)));
            ambientGround = Make((0f, new Color(.25f, .21f, .19f)), (1f, new Color(.05f, .05f, .07f)));
        }

        /// <summary>Remember each night light's full intensity (the value set in the scene).</summary>
        public void CaptureNightLights()
        {
            nightLightFullIntensity.Clear();
            foreach (var l in nightLights) nightLightFullIntensity.Add(l ? l.intensity : 0f);
        }

        private void Update()
        {
            if (Application.isPlaying && runClock && progress < 1f)
                progress = Mathf.Min(1f, progress + Time.deltaTime * clockSpeed / eveningLength);
            Apply();
        }

        private void OnValidate() => Apply();

        /// <summary>Push the current progress to the sun, moon, sky, ambient light and night lights.</summary>
        public void Apply()
        {
            if (sunColor == null) ApplyDefaults();
            float t = progress;

            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(startElevation, endElevation, t), sunAzimuth, 0);
                sun.color = sunColor.Evaluate(t);
                sun.intensity = Mathf.Max(0f, sunIntensity.Evaluate(t));
                sun.enabled = sun.intensity > .001f;
                RenderSettings.sun = sun;
            }
            if (moon)
            {
                moon.intensity = Mathf.Max(0f, moonIntensity.Evaluate(t));
                moon.enabled = moon.intensity > .001f;
            }

            if (sky)
            {
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", skyTint.Evaluate(t));
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", groundColor.Evaluate(t));
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", skyExposure.Evaluate(t));
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", atmosphereThickness.Evaluate(t));
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky.Evaluate(t);
            RenderSettings.ambientEquatorColor = ambientEquator.Evaluate(t);
            RenderSettings.ambientGroundColor = ambientGround.Evaluate(t);

            if (nightLightFullIntensity.Count != nightLights.Count) CaptureNightLights();
            float on = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lightsOnRange.x, lightsOnRange.y, t));
            for (int i = 0; i < nightLights.Count; i++)
            {
                var l = nightLights[i];
                if (!l) continue;
                l.intensity = nightLightFullIntensity[i] * on;
                l.enabled = on > .001f;
            }
        }

        private static Gradient Make(params (float time, Color color)[] keys)
        {
            var g = new Gradient();
            var c = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) c[i] = new GradientColorKey(keys[i].color, keys[i].time);
            g.SetKeys(c, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }
    }
}
