using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// The framework's own glass, the same on every pane of every body. The game's glass material is all but clear, so a pane you
	/// can wind down or shoot out would be hard to see. This one is drawn in code, in the game's pixel style: a pale tint,
	/// two bright streaks of reflection, and grime gathered at the edges.
	/// </summary>
	internal static class GlassLook
	{
		private const int Size = 64;
		private static Material material;

		public static bool Enabled => Mod.GlassTexture.Value;

		public static Material Material
		{
			get
			{
				if (material == null)
				{
					Prepare(null);
				}
				return material;
			}
		}

		/// <summary>
		/// Makes the material from the game's own glass material when there is one: it is already see-through and drawn in the
		/// right order, so only its picture changes. Without one, a plain see-through sprite material.
		/// </summary>
		public static void Prepare(Material gameGlass)
		{
			if (material != null)
			{
				return;
			}
			Texture2D tex = Texture();
			if (gameGlass != null)
			{
				material = new Material(gameGlass) { name = "Windshield glass", hideFlags = HideFlags.HideAndDontSave };
				foreach (string t in new[] { "_BaseMap", "_MainTex" })
				{
					if (material.HasProperty(t))
					{
						material.SetTexture(t, tex);
						material.SetTextureScale(t, Vector2.one);
						material.SetTextureOffset(t, Vector2.zero);
					}
				}
				foreach (string c in new[] { "_BaseColor", "_Color" })
				{
					if (material.HasProperty(c))
					{
						material.SetColor(c, Color.white);
					}
				}
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: glass drawn with the game's '{gameGlass.name}' ({gameGlass.shader.name}, queue {gameGlass.renderQueue}) and the framework's texture");
				}
			}
			else
			{
				material = new Material(Shader.Find("Sprites/Default")) { name = "Windshield glass", hideFlags = HideFlags.HideAndDontSave, mainTexture = tex, renderQueue = 3000 };
			}
		}

		public static Texture2D Texture()
		{
			var px = new Color32[Size * Size];
			var rng = new System.Random(4163360);
			float tint = Mathf.Clamp01(Mod.GlassTint.Value);
			float opacity = Mathf.Clamp01(Mod.GlassOpacity.Value);
			for (int y = 0; y < Size; y++)
			{
				for (int x = 0; x < Size; x++)
				{
					// Base: a cool, faint tint.
					float r = 170, g = 205, b = 220, a = 255f * tint;

					// Grime: darker and denser towards the frame, heaviest along the bottom where the wiper and the seal don't reach.
					float edge = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y * 0.6f, Size - 1 - y)) / (Size * 0.5f);
					float grime = Mathf.Clamp01(1f - edge * 5f);
					grime *= grime;
					if (grime > 0f)
					{
						r = Mathf.Lerp(r, 92, grime);
						g = Mathf.Lerp(g, 96, grime);
						b = Mathf.Lerp(b, 84, grime);
						a = Mathf.Lerp(a, 150, grime * 0.8f);
					}

					// Dust specks.
					if (rng.NextDouble() < 0.03)
					{
						r = Mathf.Lerp(r, 120, 0.6f);
						g = Mathf.Lerp(g, 118, 0.6f);
						b = Mathf.Lerp(b, 104, 0.6f);
						a = Mathf.Max(a, 110);
					}

					// Two diagonal streaks of reflected sky.
					float d = x + y * 0.8f;
					if (Mathf.Abs(d - 40f) < 3f || Mathf.Abs(d - 50f) < 1.2f)
					{
						r = 235;
						g = 248;
						b = 255;
						a = Mathf.Max(a, Mathf.Abs(d - 40f) < 3f ? 95 : 70);
					}
					a *= opacity;
					px[y * Size + x] = new Color32((byte)r, (byte)g, (byte)b, (byte)Mathf.Clamp(a, 0, 255));
				}
			}
			var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
			{
				name = "windshield_glass",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			tex.SetPixels32(px);
			tex.Apply(false, false);
			return tex;
		}
	}
}
