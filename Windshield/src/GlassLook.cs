using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// The framework's own glass, the same on every pane of every body. The game's glass material is all but clear, so a pane you
	/// can wind down or shoot out would be hard to see. This one is drawn in code, in the game's pixel style: a pale tint,
	/// two bright streaks of reflection, and grime gathered at the edges. At night the reflections are dimmed: there is no sky
	/// to reflect, and they'd only get in the way of the headlights.
	/// The windshield draws its own copy of this texture, live, with rain and the wipers on it (see <see cref="Wipers"/>).
	/// </summary>
	internal static class GlassLook
	{
		public const int Size = 64;
		private static Material material;
		private static bool materialNight;
		private static float materialOpacity = -1f;

		/// <summary>The glass as drawn, and how much of each pixel is grime or dust (0 to 1), which wiping takes off.</summary>
		public static Color32[] Pixels;
		public static float[] Grime;

		public static bool Enabled => Mod.GlassTexture.Value;

		public static Material Material
		{
			get
			{
				if (material == null)
				{
					Prepare(null, false);
				}
				return material;
			}
		}

		/// <summary>
		/// Makes the material, once per kind of race (day or night). It is a copy of the game's own glass material when there is
		/// one: that is already see-through and drawn in the right order, so only its picture changes. Without one, a plain
		/// see-through sprite material.
		/// </summary>
		public static void Prepare(Material gameGlass, bool night)
		{
			float opacity = Mathf.Clamp01(Mod.GlassOpacity.Value);
			if (material != null && materialNight == night && Mathf.Approximately(materialOpacity, opacity))
			{
				return;
			}
			if (material != null)
			{
				Object.Destroy(material.mainTexture);
				Object.Destroy(material);
			}
			materialNight = night;
			materialOpacity = opacity;
			Texture2D tex = Texture(night);
			if (gameGlass != null)
			{
				material = new Material(gameGlass) { name = "Windshield glass", hideFlags = HideFlags.HideAndDontSave };
				foreach (string c in new[] { "_BaseColor", "_Color" })
				{
					if (material.HasProperty(c))
					{
						material.SetColor(c, Color.white);
					}
				}
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: glass drawn with the game's '{gameGlass.name}' ({gameGlass.shader.name}) and the framework's texture{(night ? ", night" : "")}");
				}
			}
			else
			{
				material = new Material(Shader.Find("Sprites/Default")) { name = "Windshield glass", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3000 };
			}
			SetTexture(material, tex);
		}

		/// <summary>A copy of the glass material that draws <paramref name="texture"/>: the windshield's own, live picture.</summary>
		public static Material WithTexture(Texture2D texture)
		{
			var m = new Material(Material) { name = "Windshield glass (live)", hideFlags = HideFlags.HideAndDontSave };
			SetTexture(m, texture);
			return m;
		}

		private static void SetTexture(Material m, Texture2D tex)
		{
			m.mainTexture = tex;
			foreach (string t in new[] { "_BaseMap", "_MainTex" })
			{
				if (m.HasProperty(t))
				{
					m.SetTexture(t, tex);
					m.SetTextureScale(t, Vector2.one);
					m.SetTextureOffset(t, Vector2.zero);
				}
			}
		}

		public static Texture2D NewTexture(string name)
		{
			return new Texture2D(Size, Size, TextureFormat.RGBA32, false)
			{
				name = name,
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
		}

		private static Texture2D Texture(bool night)
		{
			var px = new Color32[Size * Size];
			var grime = new float[Size * Size];
			var rng = new System.Random(4163360);
			float tint = Mathf.Clamp01(Mod.GlassTint.Value);
			float opacity = Mathf.Clamp01(Mod.GlassOpacity.Value);
			for (int y = 0; y < Size; y++)
			{
				for (int x = 0; x < Size; x++)
				{
					// Base: a cool, faint tint.
					float r = 170, g = 205, b = 220, a = 255f * tint;
					float dirt = 0f;

					// Grime: darker and denser towards the frame, heaviest along the bottom where the wiper and the seal don't reach.
					float edge = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y * 0.6f, Size - 1 - y)) / (Size * 0.5f);
					float g2 = Mathf.Clamp01(1f - edge * 5f);
					g2 *= g2;
					if (g2 > 0f)
					{
						r = Mathf.Lerp(r, 92, g2);
						g = Mathf.Lerp(g, 96, g2);
						b = Mathf.Lerp(b, 84, g2);
						a = Mathf.Lerp(a, 150, g2 * 0.8f);
						dirt = g2;
					}

					// Dust specks.
					if (rng.NextDouble() < 0.03)
					{
						r = Mathf.Lerp(r, 120, 0.6f);
						g = Mathf.Lerp(g, 118, 0.6f);
						b = Mathf.Lerp(b, 104, 0.6f);
						a = Mathf.Max(a, 110);
						dirt = 1f;
					}

					// Two diagonal streaks of reflected sky; faint at night.
					float d = x + y * 0.8f;
					if (Mathf.Abs(d - 40f) < 3f || Mathf.Abs(d - 50f) < 1.2f)
					{
						float shine = night ? 0.35f : 1f;
						r = Mathf.Lerp(r, 235, shine);
						g = Mathf.Lerp(g, 248, shine);
						b = Mathf.Lerp(b, 255, shine);
						a = Mathf.Max(a, (Mathf.Abs(d - 40f) < 3f ? 95 : 70) * shine);
					}
					a *= opacity;
					px[y * Size + x] = new Color32((byte)r, (byte)g, (byte)b, (byte)Mathf.Clamp(a, 0, 255));
					grime[y * Size + x] = dirt;
				}
			}
			Pixels = px;
			Grime = grime;
			Texture2D tex = NewTexture("windshield_glass");
			tex.SetPixels32(px);
			tex.Apply(false, false);
			return tex;
		}
	}
}
