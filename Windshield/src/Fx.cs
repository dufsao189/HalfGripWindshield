using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>Pictures, sounds and effects, all made in code: the mod ships no asset files.</summary>
	internal static class Art
	{
		/// <summary>A window crank seen face on: a round boss, an arm and a knob. Pivot at the boss, so it turns about it.</summary>
		public static Sprite Crank(float diameter)
		{
			const int n = 32;
			var px = new Color32[n * n];
			var frame = new Color32(30, 28, 30, 255);
			var grey = new Color32(96, 92, 96, 255);
			var light = new Color32(170, 166, 170, 255);
			var black = new Color32(18, 14, 16, 255);
			var knob = new Color32(60, 50, 46, 255);
			void Disc(float cx, float cy, float r, Color32 c)
			{
				for (int y = 0; y < n; y++)
				{
					for (int x = 0; x < n; x++)
					{
						float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
						if (dx * dx + dy * dy <= r * r)
						{
							px[y * n + x] = c;
						}
					}
				}
			}
			void Line(Vector2 a, Vector2 b, float w, Color32 c)
			{
				for (int y = 0; y < n; y++)
				{
					for (int x = 0; x < n; x++)
					{
						var p = new Vector2(x + 0.5f, y + 0.5f);
						float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
						if ((a + (b - a) * t - p).magnitude <= w * 0.5f)
						{
							px[y * n + x] = c;
						}
					}
				}
			}
			Line(new Vector2(16, 16), new Vector2(27, 25), 4f, grey);
			Line(new Vector2(16, 16), new Vector2(27, 25), 2f, light);
			Disc(16, 16, 6f, frame);
			Disc(16, 16, 4.5f, grey);
			Disc(16, 16, 1.5f, frame);
			Disc(27, 25, 4f, black);
			Disc(26.4f, 25.6f, 2f, knob);
			var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "windshield_crank" };
			tex.SetPixels32(px);
			tex.Apply(false, false);
			Sprite s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / Mathf.Max(0.01f, diameter), 0, SpriteMeshType.FullRect);
			s.hideFlags = HideFlags.HideAndDontSave;
			return s;
		}
	}

	internal static class Sfx
	{
		private const int Rate = 44100;
		private static readonly System.Random rng = new System.Random(4163360);
		private static AudioClip click, thunk, shatter;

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
