using BepInEx.Configuration;
using BepInEx.Logging;
using HalfGripTools;
using UnityEngine;

namespace WindshieldFramework
{
	public class Mod : HalfGripMod
	{
		internal static ManualLogSource Log;

		internal static ConfigEntry<float> ShatterDamage;
		internal static ConfigEntry<bool> GlassTexture;
		internal static ConfigEntry<float> GlassTint;
		internal static ConfigEntry<float> GlassOpacity;
		internal static ConfigEntry<WiperMode> WiperMode;
		internal static ConfigEntry<KeyCode> WiperKey;
		internal static ConfigEntry<float> WetOpacity;
		internal static ConfigEntry<float> WetFilmSeconds;
		internal static ConfigEntry<bool> PlayerShotsShatter;
		internal static ConfigEntry<bool> EnemyShotsShatter;
		internal static ConfigEntry<float> CrankTurns;
		internal static ConfigEntry<bool> ReverseCranks;
		internal static ConfigEntry<float> OpenEnough;
		internal static ConfigEntry<float> TossSpeed;
		internal static ConfigEntry<AmmoLossMode> AmmoLoss;
		internal static ConfigEntry<float> MirrorMaxSpeed;
		internal static ConfigEntry<bool> DumpInfo;

		private static GameObject runner;

		public override void Load(ModContext ctx)
		{
			Log = ctx.Log;

			ShatterDamage = ctx.Config.Bind("Glass", "ShatterDamage", 5f, "Health your car loses for each of its own windows you shoot out. Windows broken by anything else (enemy fire) cost nothing extra.");
			GlassTexture = ctx.Config.Bind("Glass", "GlassTexture", true, "Draw every pane with the framework's own glass (a tint, reflections and grime) so you can see it. Off: the game's own, nearly clear glass.");
			GlassTint = ctx.Config.Bind("Glass", "GlassTint", 0.18f, "How strong the framework glass's tint is in the clear middle of a pane (0 to 1).");
			GlassOpacity = ctx.Config.Bind("Glass", "GlassOpacity", 0.54f, "How solid the whole framework glass is, tint, reflections and grime together (0 clear to 1).");
			// 0.67 was the default before 0.2.0. BepInEx keeps a value already in the .cfg, so move the old default to the new one.
			if (Mathf.Abs(GlassOpacity.Value - 0.67f) < 0.001f)
			{
				GlassOpacity.Value = 0.54f;
				Log.LogInfo("Windshield: GlassOpacity moved from the old default 0.67 to the new 0.54");
			}
			WiperMode = ctx.Config.Bind("Wipers", "Mode", WindshieldFramework.WiperMode.Auto, "Auto: the windshield wipers run by themselves in rain and snow, and the wiper key switches them. Manual: only the key does. Off: no wipers.");
			WiperKey = ctx.Config.Bind("Wipers", "Key", KeyCode.V, "Switches the wipers on and off.");
			WetOpacity = ctx.Config.Bind("Wipers", "WetOpacity", 0.5f, "How solid the water on an unwiped windshield gets in rain or snow (0 to 1).");
			WetFilmSeconds = ctx.Config.Bind("Wipers", "WetFilmSeconds", 8f, "Seconds of rain for wiped glass to be covered in water again.");
			PlayerShotsShatter = ctx.Config.Bind("Glass", "PlayerShotsShatter", true, "Your own shots break the glass they pass through, the windshield included.");
			EnemyShotsShatter = ctx.Config.Bind("Glass", "EnemyShotsShatter", true, "Enemy bullets that hit your car's glass break it.");
			CrankTurns = ctx.Config.Bind("Windows", "CrankTurns", 2f, "Full turns of a door crank to wind its window all the way down (or back up).");
			ReverseCranks = ctx.Config.Bind("Windows", "ReverseCranks", false, "Swap which way the cranks turn: on, the way that winds a window down winds it up instead.");
			OpenEnough = ctx.Config.Bind("Windows", "OpenEnough", 0.75f, "How far down (0 to 1) a side window must be before things fit through it.");
			TossSpeed = ctx.Config.Bind("Throwing", "TossSpeed", 8f, "How fast (cockpit units a second, upwards) a throwable must leave the top of the screen to go over your shoulder and out of the rear window.");
			MirrorMaxSpeed = ctx.Config.Bind("Throwing", "MirrorMaxSpeed", 2.5f, "Let go of a throwable on the rear-view mirror slower than this and it drops out of the rear window. Faster, it bounces off.");
			AmmoLoss = ctx.Config.Bind("Throwing", "AmmoLoss", AmmoLossMode.Hardcore, "Magazines thrown out of an open window are lost on the track. Hardcore: only in Hardcore runs. Always: in every run. Off: they always come back to the rack.");
			DumpInfo = ctx.Config.Bind("Debug", "DumpInfo", true, "Write the panes found, cranks, throws and breaks to the BepInEx log.");

			ctx.PatchAll();

			// The player car turns up with each race scene. A small object that outlives scene loads puts the glasshouse on it.
			runner = new GameObject("Windshield");
			Object.DontDestroyOnLoad(runner);
			runner.AddComponent<Runner>();
		}

		public override void Unload()
		{
			if (runner != null)
			{
				Object.Destroy(runner);
			}
			foreach (Glasshouse g in Object.FindObjectsByType<Glasshouse>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				g.Remove();
			}
		}

		private class Runner : MonoBehaviour
		{
			private float next;

			private void Update()
			{
				if (Time.unscaledTime < next)
				{
					return;
				}
				next = Time.unscaledTime + 0.5f;
				if (Glasshouse.Current == null)
				{
					try
					{
						Glasshouse.Ensure();
					}
					catch (System.Exception e)
					{
						Log.LogWarning("Windshield: could not fit the glass: " + e);
						next = Time.unscaledTime + 10f;
					}
				}
			}
		}
	}
}
