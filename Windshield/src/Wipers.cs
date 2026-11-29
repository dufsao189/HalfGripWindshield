using HalfGripTools;
using UnityEngine;

namespace WindshieldFramework
{
	internal enum WiperMode
	{
		/// <summary>On by themselves when it rains or snows; the wiper key switches them either way.</summary>
		Auto,
		/// <summary>Only the wiper key switches them on and off.</summary>
		Manual,
		/// <summary>No wipers.</summary>
		Off
	}

	/// <summary>
	/// The windshield's wipers, and the glass they wipe. The windshield draws its own copy of the glass texture, redrawn a few
	/// times a second:
	/// - in rain or snow a film of water builds up on it, with droplets, until it's hard to see through;
	/// - the two wiper arms (3D, outside the glass) sweep arcs clear of water, and of most of the grime too;
	/// - left alone, wiped glass gets wet and dirty again, quickly in the rain and slowly in the dry.
	/// </summary>
	internal class Wipers : MonoBehaviour
	{
		// The sweep: from resting along the bottom of the glass, up through this many degrees and back. Like rain-sensing wipers, a
		// sweep takes SlowCycle seconds in a drizzle and FastCycle in the heaviest rain.
		private const float Sweep = 145f;
		private const float Rest = 4f;
		private const float SlowCycle = 1.9f;
		private const float FastCycle = 0.75f;
		private const float RedrawEvery = 0.05f;
		// How far below the bottom of the glass the spindles are, in metres.
		private const float PivotDrop = 0.12f;
		// How far the arms stand off the glass, in metres.
		private const float Clearance = 0.035f;

		private Glasshouse house;
		private Pane pane;
		private Texture2D texture;
		private Material material;
		private readonly Color32[] px = new Color32[GlassLook.Size * GlassLook.Size];
		private readonly float[] water = new float[GlassLook.Size * GlassLook.Size];
		private readonly float[] clean = new float[GlassLook.Size * GlassLook.Size];
		private readonly bool[] drop = new bool[GlassLook.Size * GlassLook.Size];
		private System.Random rng = new System.Random(4163360);

		// The arms, in metres on the glass from its bottom left corner
		private readonly Vector2[] pivots = new Vector2[2];
		private float length;
		private readonly Transform[] arms = new Transform[2];
		private Transform body;
		private Vector3 outB, acrossB, upB;
		private float rain;

		private bool running;
		private float phase;
		private float angle, drawnAngle;
		private float redrawAt;
		private bool parked = true;

		public bool Running => running;

		public static Wipers Create(Glasshouse house, Pane pane, Transform glass)
		{
			var w = house.gameObject.AddComponent<Wipers>();
			w.house = house;
			w.pane = pane;
			w.Build(glass);
			return w;
		}

		private void Build(Transform glass)
		{
			// The live glass
			if (GlassLook.Enabled)
			{
				texture = GlassLook.NewTexture("windshield_live");
				material = GlassLook.WithTexture(texture);
				pane.SetMaterial(material);
				for (int i = 0; i < water.Length; i++)
				{
					// A wet race starts with the glass already wet.
					water[i] = house.Wet ? 0.8f : 0f;
				}
			}

			// The arms: two, side by side, pivoting just below the glass, parked pointing across it.
			Vector2 size = pane.PlaneSize;
			// A little over a third of the glass across (20 cm more than that, from testing: they reach further up), and never taller
			// than the glass.
			length = Mathf.Min(size.y * 0.95f, size.x * 0.36f + 0.2f);
			// The spindles sit PivotDrop below the glass, down in the scuttle where the dash hides them, and the arms are that much
			// longer, so the wiped arcs still reach as high.
			length += PivotDrop;
			pivots[0] = new Vector2(size.x * 0.30f, -size.y * 0.02f - PivotDrop);
			pivots[1] = new Vector2(size.x * 0.68f, -size.y * 0.02f - PivotDrop);
			body = DoorCards.BodyOf(glass, house.transform);
			Transform car = house.transform;
			outB = body.InverseTransformDirection(car.TransformDirection(pane.Outward));
			acrossB = body.InverseTransformDirection(car.TransformDirection(pane.Across));
			upB = body.InverseTransformDirection(car.TransformDirection(pane.UpPane));
			int layer = glass.gameObject.layer;
			for (int k = 0; k < 2; k++)
			{
				var pivot = new GameObject("Wiper " + (k + 1));
				pivot.layer = layer;
				pivot.transform.SetParent(body, false);
				// Local z out of the glass, local y along the arm.
				Part(pivot.transform, PrimitiveType.Cylinder, "Spindle", new Vector3(0f, 0f, -0.01f), new Vector3(0.05f, 0.02f, 0.05f), true);
				Part(pivot.transform, PrimitiveType.Cube, "Arm", new Vector3(0f, length * 0.5f, 0f), new Vector3(0.022f, length, 0.012f), false);
				Part(pivot.transform, PrimitiveType.Cube, "Blade", new Vector3(0f, length * 0.62f, -0.014f), new Vector3(0.03f, length * 0.74f, 0.016f), false);
				arms[k] = pivot.transform;
			}
			running = Mod.WiperMode.Value == WiperMode.Auto && house.Wet;
			angle = drawnAngle = Rest;
			rain = RainOnGlass();
			Pose();
			if (Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: wipers fitted, {length:0.00} long on a {size.x:0.00} x {size.y:0.00} windshield curved {Bulge():0.00} deep, {(running ? "running" : "parked")}; key {Mod.WiperKey.Value}");
			}
		}

		private void Part(Transform parent, PrimitiveType type, string name, Vector3 at, Vector3 size, bool alongZ)
		{
			GameObject p = GameObject.CreatePrimitive(type);
			Object.DestroyImmediate(p.GetComponent<Collider>());
			p.name = name;
			p.layer = parent.gameObject.layer;
			p.transform.SetParent(parent, false);
			p.transform.localPosition = at;
			p.transform.localRotation = alongZ ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
			p.transform.localScale = size;
			MeshRenderer r = p.GetComponent<MeshRenderer>();
			r.sharedMaterial = Parts.Wiper;
			r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		// How much the glass bulges between its middle and its edges.
		private float Bulge()
		{
			Vector2 size = pane.PlaneSize;
			float lo = float.MaxValue, hi = float.MinValue;
			for (int i = 0; i <= 8; i++)
			{
				for (int j = 0; j <= 8; j++)
				{
					float d = pane.DepthAt(new Vector2(size.x * i / 8f, size.y * j / 8f));
					lo = Mathf.Min(lo, d);
					hi = Mathf.Max(hi, d);
				}
			}
			return hi - lo;
		}

		// Each arm is straight, from its spindle to its tip, and both ends ride the glass: on a curved windshield the arm tilts with it
		// as it sweeps, and is lifted where the glass bulges up under its middle.
		private void Pose()
		{
			float a = angle * Mathf.Deg2Rad;
			var flat = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
			Transform car = house.transform;
			for (int k = 0; k < 2; k++)
			{
				if (arms[k] == null)
				{
					continue;
				}
				float d0 = pane.DepthAt(pivots[k]);
				float d1 = pane.DepthAt(pivots[k] + flat * length);
				float lift = 0f;
				for (int i = 1; i < 4; i++)
				{
					float t = i / 4f;
					lift = Mathf.Max(lift, pane.DepthAt(pivots[k] + flat * (length * t)) - Mathf.Lerp(d0, d1, t));
				}
				float slope = Mathf.Clamp((d1 - d0) / length, -0.6f, 0.6f);
				Vector3 dir = (acrossB * flat.x + upB * flat.y + outB * slope).normalized;
				Vector3 face = (outB - dir * Vector3.Dot(outB, dir)).normalized;
				arms[k].localPosition = body.InverseTransformPoint(car.TransformPoint(pane.PlanePoint(pivots[k], d0 + lift + Clearance)));
				arms[k].localRotation = Quaternion.LookRotation(face, dir);
			}
		}

		// How hard it's raining on the glass, 0 to 1. The game's rain is on or off, so this is how a rain sensor would feel it: rain
		// driven onto the glass harder the faster the car goes, heavier in a storm (rain with fog), lighter for snow.
		private float RainOnGlass()
		{
			WeatherProfile w = house.Weather;
			if (w == null || !(w.rain || w.snow))
			{
				return 0f;
			}
			float r = w.rain ? 0.35f : 0.2f;
			if (w.fogActive)
			{
				r += 0.25f;
			}
			float speed = house.Car != null && house.Car.rb != null ? house.Car.rb.linearVelocity.magnitude : 0f;
			r += 0.4f * Mathf.Clamp01(speed / 50f);
			return Mathf.Clamp01(r);
		}

		private void Update()
		{
			if (pane == null)
			{
				return;
			}
			// A broken windshield has nothing left to wipe.
			if (pane.Shattered)
			{
				if (running && Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo("Windshield: the windshield is broken, wipers off");
				}
				running = false;
			}
			rain = Mathf.MoveTowards(rain, RainOnGlass(), Time.deltaTime * 0.5f);

			if (GameInput.GetKeyDown(Mod.WiperKey.Value) && !Net.InRoom && !pane.Shattered)
			{
				running = !running;
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: wipers {(running ? "on" : "off")}");
				}
			}

			// The sweep. Switched off, the arms finish their sweep and park.
			if (running || !parked)
			{
				parked = false;
				float before = phase;
				phase += Time.deltaTime / Mathf.Lerp(SlowCycle, FastCycle, rain);
				if (!running && Mathf.Floor(phase) > Mathf.Floor(before))
				{
					phase = 0f;
					parked = true;
				}
				if (Mathf.Floor(phase * 2f) > Mathf.Floor(before * 2f))
				{
					SoundController.PlaySound2D(Sfx.Swish, gameObject, 0.25f);
				}
				angle = parked ? Rest : Rest + Sweep * (0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI));
				Pose();
			}

			if (texture != null && !pane.Shattered && Time.time >= redrawAt)
			{
				float dt = Time.time - (redrawAt - RedrawEvery);
				redrawAt = Time.time + RedrawEvery;
				Weather(Mathf.Clamp(dt, 0f, 0.5f));
				if (!parked)
				{
					Wipe(drawnAngle, angle);
				}
				drawnAngle = angle;
				Redraw();
			}
		}

		// Rain and snow wet the glass; dry air takes the water off. Wiped glass slowly gets its grime back.
		private void Weather(float dt)
		{
			bool wet = house.Wet;
			// Heavier rain wets the glass faster: WetFilmSeconds is for steady rain.
			float film = wet ? dt * Mathf.Lerp(0.6f, 2f, rain) / Mathf.Max(0.5f, Mod.WetFilmSeconds.Value) : -dt / 6f;
			float regrime = dt / (wet ? 25f : 120f);
			for (int i = 0; i < water.Length; i++)
			{
				water[i] = Mathf.Clamp01(water[i] + film);
				if (water[i] <= 0f)
				{
					drop[i] = false;
				}
				clean[i] = Mathf.Max(0f, clean[i] - regrime);
			}
			if (!wet)
			{
				return;
			}
			// Droplets: a few new ones each redraw, one or two pixels across.
			int n = Mathf.RoundToInt(dt * 60f * (0.5f + 1.5f * rain));
			int s = GlassLook.Size;
			for (int k = 0; k < n; k++)
			{
				int x = rng.Next(s), y = rng.Next(s);
				int r = rng.NextDouble() < 0.3 ? 1 : 0;
				for (int dy = -r; dy <= r; dy++)
				{
					for (int dx = -r; dx <= r; dx++)
					{
						int xx = x + dx, yy = y + dy;
						if (xx >= 0 && yy >= 0 && xx < s && yy < s)
						{
							int i = yy * s + xx;
							water[i] = Mathf.Max(water[i], 0.9f);
							drop[i] = true;
						}
					}
				}
			}
		}

		// Clears the arcs both blades crossed since the last redraw.
		private void Wipe(float from, float to)
		{
			float lo = Mathf.Min(from, to) - 3f, hi = Mathf.Max(from, to) + 3f;
			int s = GlassLook.Size;
			Vector2 size = pane.PlaneSize;
			float inner = length * 0.25f, outer = length * 1.02f;
			for (int y = 0; y < s; y++)
			{
				for (int x = 0; x < s; x++)
				{
					var p = new Vector2((x + 0.5f) / s * size.x, (y + 0.5f) / s * size.y);
					for (int k = 0; k < 2; k++)
					{
						Vector2 d = p - pivots[k];
						float r = d.magnitude;
						if (r < inner || r > outer)
						{
							continue;
						}
						float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
						if (a >= lo && a <= hi)
						{
							int i = y * s + x;
							water[i] = 0f;
							drop[i] = false;
							clean[i] = 1f;
							break;
						}
					}
				}
			}
		}

		private void Redraw()
		{
			Color32[] glass = GlassLook.Pixels;
			float[] grime = GlassLook.Grime;
			if (glass == null)
			{
				return;
			}
			float wetAlpha = Mathf.Clamp01(Mod.WetOpacity.Value) * 255f;
			var film = new Color(0.70f, 0.75f, 0.80f);
			var bead = new Color(0.88f, 0.92f, 0.96f);
			for (int i = 0; i < px.Length; i++)
			{
				Color c = glass[i];
				float a = glass[i].a / 255f;
				// Wiping takes off most of the grime, and some of the tint.
				a *= 1f - clean[i] * (0.45f + 0.45f * grime[i]);
				float w = water[i];
				if (w > 0f)
				{
					// Water over the glass: a grey film, brighter where it beads into drops.
					float wa = w * wetAlpha / 255f * (drop[i] ? 1.2f : 1f);
					Color wc = drop[i] ? bead : film;
					float outA = wa + a * (1f - wa);
					c = Color.Lerp(c, wc, outA > 0f ? wa / outA : 0f);
					a = outA;
				}
				c.a = Mathf.Clamp01(a);
				px[i] = c;
			}
			texture.SetPixels32(px);
			texture.Apply(false, false);
		}

		private void OnDestroy()
		{
			foreach (Transform a in arms)
			{
				if (a != null)
				{
					Object.Destroy(a.gameObject);
				}
			}
			if (material != null)
			{
				Object.Destroy(material);
			}
			if (texture != null)
			{
				Object.Destroy(texture);
			}
		}
	}
}
