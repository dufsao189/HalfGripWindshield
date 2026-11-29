// The smallest complete throwable for the Windshield Framework: a soda can stuck to the dash. Pull it off, throw it out of an
// open window (or over your shoulder through a broken rear window) and it tumbles down the road behind you. A fresh can
// appears 3 seconds later.
//
// Three parts, the same in any throwable mod:
//   1. A cockpit object the hand can carry: a FallingObject on the cockpit plane, with a sprite and a collider.
//   2. Windshield.RegisterThrowable(...) on it, saying which ways out it may take.
//   3. The callback: hide the cockpit object and make whatever happens outside the car.
using UnityEngine;
using WindshieldFramework.Shim;

namespace SodaCanExample
{
	public class Mod : HalfGripTools.HalfGripMod
	{
		private static GameObject runner;

		public override void Load(HalfGripTools.ModContext ctx)
		{
			if (!Windshield.Available)
			{
				ctx.Log.LogError("Soda Can needs the Windshield Framework");
				return;
			}
			runner = new GameObject("SodaCan runner");
			Object.DontDestroyOnLoad(runner);
			runner.AddComponent<Dispenser>();
		}

		public override void Unload()
		{
			if (runner != null)
			{
				Object.Destroy(runner);
			}
		}
	}

	/// <summary>Keeps one can on the dash of the player's car while a race is on.</summary>
	internal class Dispenser : MonoBehaviour
	{
		private Can can;
		private float nextCanAt;

		private void Update()
		{
			// Ready: in a race, with the player's glass split into windows.
			if (!Windshield.Ready || can != null || Time.time < nextCanAt)
			{
				return;
			}
			CarControllerNew car = PlayerCar();
			if (car == null || car.interiorCamera == null)
			{
				return;
			}
			can = Can.Create(car.interiorCamera);
			// 2. Out of a side window, or tossed over the shoulder through the rear window. Any speed is fine (0).
			Windshield.RegisterThrowable(can, "side,toss", 0f, Thrown);
		}

		// 3. The can left the car through `pane`, at `at` (a world point just outside), moving at `velocity` (the car's own
		// velocity plus the throw).
		private void Thrown(string pane, Vector3 at, Vector3 velocity)
		{
			Destroy(can.gameObject);
			can = null;
			nextCanAt = Time.time + 3f;

			GameObject outside = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			outside.name = "Thrown soda can";
			outside.transform.position = at;
			outside.transform.localScale = new Vector3(0.12f, 0.08f, 0.12f);
			outside.GetComponent<Renderer>().material.color = new Color(0.8f, 0.1f, 0.1f);
			Rigidbody rb = outside.AddComponent<Rigidbody>();
			rb.mass = 0.3f;
			rb.linearVelocity = velocity;
			rb.angularVelocity = Random.insideUnitSphere * 20f;
			Destroy(outside, 10f);
		}

		private static CarControllerNew PlayerCar()
		{
			foreach (CarControllerNew c in Object.FindObjectsByType<CarControllerNew>(FindObjectsSortMode.None))
			{
				if (c.isPlayer)
				{
					return c;
				}
			}
			return null;
		}
	}

	/// <summary>1. The can in the cockpit. A FallingObject: the game's class for things the hand carries (like magazines).</summary>
	internal class Can : FallingObject
	{
		// The cockpit is a flat plane in front of the interior camera; things on it live in their parent's local XY. Its sprites
		// all have sorting order 0, so they are drawn by depth: the camera looks along +z, and the dash parts sit at about z 0.1
		// to 0.6. At -0.3 the can is in front of all of them, so the shifter or an item can't hide it.
		private const float PlaneZ = -0.3f;
		private Vector3 rest;

		public static Can Create(Camera interiorCamera)
		{
			// The cockpit root: the interior camera sits under Head, under CarInterior.
			Transform cockpit = interiorCamera.transform.parent.parent;
			var go = new GameObject("SodaCan");
			go.layer = interiorCamera.gameObject.layer;
			go.transform.SetParent(cockpit, false);

			// A rest spot on the dash, found from a point of the view (just right of centre, a third of the way up).
			Ray ray = interiorCamera.ViewportPointToRay(new Vector3(0.55f, 0.33f, 0f));
			var plane = new Plane(cockpit.forward, cockpit.TransformPoint(new Vector3(0f, 0f, PlaneZ)));
			plane.Raycast(ray, out float d);
			Vector3 rest = cockpit.InverseTransformPoint(ray.GetPoint(d));
			rest.z = PlaneZ;

			var art = new GameObject("Sprite");
			art.layer = go.layer;
			art.transform.SetParent(go.transform, false);
			var sprite = art.AddComponent<SpriteRenderer>();
			sprite.sprite = Picture();
			// Drawn and lit like the cockpit's own sprites: copy the material and sorting layer of one of them.
			foreach (SpriteRenderer like in cockpit.GetComponentsInChildren<SpriteRenderer>())
			{
				if (like.sharedMaterial != null && like.gameObject.layer == go.layer)
				{
					sprite.sharedMaterial = like.sharedMaterial;
					sprite.sortingLayerID = like.sortingLayerID;
					break;
				}
			}

			// What the hand can grab: a box the size of the sprite.
			var hit = go.AddComponent<InteriorSquareCollider>();
			hit.width = 0.5f;
			hit.height = 0.8f;
			hit.hitBoxExpand = 0.1f;
			hit.sortingLayer = 5;

			Can can = go.AddComponent<Can>();
			can.rest = rest;
			can.isPhysicsControlled = false;
			can.gravity = new Vector2(0f, -14f);
			can.breakOffForce = 0.25f;
			// Grabbable adopts its pose in Awake, so put it at rest afterwards, then stick it to the dash.
			can.ResetRestPose(rest, Quaternion.identity);
			can.Stick();
			return can;
		}

		protected override void Update()
		{
			base.Update();
			// Dropped inside the car (not out of a window): back onto the dash.
			if (!stuck && !IsGrabbed && position.y < rest.y - 6f)
			{
				velocity = Vector2.zero;
				ResetRestPose(rest, Quaternion.identity);
				Stick();
			}
		}

		// An 8 x 13 pixel red can, 0.5 units wide.
		private static Sprite Picture()
		{
			var tex = new Texture2D(8, 13) { filterMode = FilterMode.Point };
			for (int y = 0; y < 13; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					bool rim = y == 0 || y == 12;
					bool label = y >= 5 && y <= 7;
					tex.SetPixel(x, y, rim ? new Color(0.7f, 0.7f, 0.72f) : label ? Color.white : new Color(0.75f, 0.08f, 0.1f));
				}
			}
			tex.Apply();
			return Sprite.Create(tex, new Rect(0, 0, 8, 13), new Vector2(0.5f, 0.5f), 16f);
		}
	}
}
