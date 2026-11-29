using UnityEngine;

namespace WindshieldFramework
{
	// Sounds and effects, all made in code: the mod ships no asset files. (Glass texture: GlassLook.cs.)
	internal static class Sfx
	{
		private const int Rate = 44100;
		private static readonly System.Random rng = new System.Random(4163360);
		private static AudioClip click, thunk, shatter, swish;

		/// <summary>A wiper blade turning at the end of its sweep: a soft rubbery swish.</summary>
		public static AudioClip Swish => swish ??= Make("windshield_swish", 0.25f, t =>
		{
			float env = Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI);
			return (Noise() * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 140f) * 0.3f) * env * 0.5f;
		});

		private static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

		private static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
		{
			int count = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
			var data = new float[count];
			for (int i = 0; i < count; i++)
			{
				data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
			}
			AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
			clip.SetData(data, 0);
			clip.hideFlags = HideFlags.HideAndDontSave;
			return clip;
		}

		/// <summary>A ratchet tick: a quarter turn of a crank.</summary>
		public static AudioClip Click => click ??= Make("windshield_click", 0.03f, t => Noise() * Mathf.Exp(-t * 260f) * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 2400f) * Mathf.Exp(-t * 300f) * 0.4f);

		/// <summary>Something knocking against glass.</summary>
		public static AudioClip Thunk => thunk ??= Make("windshield_thunk", 0.12f, t => Mathf.Sin(t * 2f * Mathf.PI * 180f) * Mathf.Exp(-t * 40f) * 0.8f + Noise() * Mathf.Exp(-t * 120f) * 0.2f);

		/// <summary>A pane breaking.</summary>
		public static AudioClip Shatter => shatter ??= Make("windshield_shatter", 0.9f, t =>
		{
			float burst = Noise() * Mathf.Exp(-t * 9f) * 0.7f;
			float tinkle = Mathf.Sin(t * 2f * Mathf.PI * (3200f + 900f * Mathf.Sin(t * 37f))) * Mathf.Exp(-t * 5f) * 0.25f * (Noise() > 0.6f ? 1f : 0.2f);
			return burst + tinkle;
		});
	}

	internal static class Fx
	{
		private static Material shardMaterial;

		/// <summary>A burst of glass bits blown out of a broken pane.</summary>
		public static void Shards(Vector3 at, Vector3 outward, float size)
		{
			if (shardMaterial == null)
			{
				shardMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Windshield shards", hideFlags = HideFlags.HideAndDontSave };
			}
			var go = new GameObject("Windshield shards");
			go.SetActive(false);
			go.transform.position = at;
			go.transform.rotation = Quaternion.LookRotation(outward.sqrMagnitude > 1e-6f ? outward : Vector3.up);
			var ps = go.AddComponent<ParticleSystem>();
			ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			var main = ps.main;
			main.duration = 0.1f;
			main.loop = false;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.88f, 0.95f, 0.9f), new Color(1f, 1f, 1f, 0.6f));
			main.gravityModifier = 1.2f;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 80;
			var emission = ps.emission;
			emission.rateOverTime = 0f;
			emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(size * 25f), 15, 60)) });
			var shape = ps.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = 50f;
			shape.radius = Mathf.Max(0.1f, size * 0.3f);
			go.GetComponent<ParticleSystemRenderer>().sharedMaterial = shardMaterial;
			go.SetActive(true);
			ps.Play();
			Object.Destroy(go, 3f);
		}
	}
}
