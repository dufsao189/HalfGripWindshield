using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// A window crank on a front door. It is a cockpit part (the hand grabs it like the gear lever), but it is pinned to a point
	/// on the 3D door just below the window's sill: every frame that point is found on the screen and the crank is put there in
	/// the cockpit's plane. The game widens both cameras' view with speed, so anything placed by screen position alone drifts
	/// off the door. Grab it and circle the cursor round it: every turn winds the window further down, whichever way.
	/// </summary>
	internal class Crank : Grabbable
	{
		// How far below the sill and in from the glass the crank sits on the door, in car units.
		private const float BelowSill = 0.3f;
		private const float Inset = 0.08f;
		// The cockpit plane the crank lives in, in the interior's space, and its size there.
		private const float PlaneZ = 0.6f;
		private const float Diameter = 1.3f;

		private Glasshouse house;
		private Pane pane;
		private SpriteRenderer sprite;
		private InteriorCircleCollider hit;

		private float lastHand;
		private bool haveLast;
		private float sinceClick;

		public static Crank Create(Glasshouse house, Pane pane)
		{
			if (house.Interior == null || house.InteriorCamera == null || house.WorldCamera == null)
			{
				Mod.Log.LogWarning("Windshield: no cockpit or camera found, so the " + pane.Id + " window has no crank");
				return null;
			}
			Transform interior = house.Interior;
			var go = new GameObject("Crank " + pane.Id);
			go.layer = house.InteriorCamera.gameObject.layer;
			go.transform.SetParent(interior, false);
			go.transform.localPosition = new Vector3(0f, 0f, PlaneZ);

			var art = new GameObject("Sprite");
			art.layer = go.layer;
			art.transform.SetParent(go.transform, false);
			var sr = art.AddComponent<SpriteRenderer>();
			sr.sprite = Art.Crank(Diameter);
			SpriteRenderer like = CockpitSprite(interior);
			if (like != null)
			{
				sr.sharedMaterial = like.sharedMaterial;
				sr.sortingLayerID = like.sortingLayerID;
			}

			var collider = go.AddComponent<InteriorCircleCollider>();
			collider.radius = Diameter * 0.45f;
			collider.hitBoxExpand = 0.15f;
			collider.sortingLayer = 5;

			var crank = go.AddComponent<Crank>();
			crank.house = house;
			crank.pane = pane;
			crank.sprite = sr;
			crank.hit = collider;
			return crank;
		}

		// A sprite of the cockpit's own, so ours are drawn and lit the same way.
		private static SpriteRenderer CockpitSprite(Transform interior)
		{
			SpriteRenderer found = null;
			foreach (SpriteRenderer sr in interior.GetComponentsInChildren<SpriteRenderer>(true))
			{
				if (sr.sharedMaterial != null && sr.sortingOrder == 0)
				{
					found = sr;
					if (sr.gameObject.activeInHierarchy)
					{
						break;
					}
				}
			}
			return found;
		}

		protected override void Awake()
		{
			keepPhysicalCursorClose = false;
			isPhysicsControlled = false;
			base.Awake();
		}

		private void LateUpdate()
		{
			if (house == null || pane == null)
			{
				return;
			}
			bool show = Place();
			if (sprite.enabled != show)
			{
				sprite.enabled = show;
			}
			if (hit.enabled != show && !IsGrabbed)
			{
				hit.enabled = show;
			}
		}

		// Finds the door point on the screen and puts the crank over it. False when the point is off the screen.
		private bool Place()
		{
			Transform car = house.transform;
			Vector3 onDoor = car.TransformPoint(pane.SillMiddle + Vector3.down * BelowSill - new Vector3(pane.Side, 0f, 0f) * Inset);
			Vector3 screen = house.WorldCamera.WorldToScreenPoint(onDoor);
			float margin = Screen.height * 0.02f;
			if (screen.z <= 0f || screen.x < margin || screen.x > Screen.width - margin || screen.y < margin || screen.y > Screen.height - margin)
			{
				return false;
			}
			Ray ray = house.InteriorCamera.ScreenPointToRay(screen);
			Transform interior = house.Interior;
			var plane = new Plane(interior.forward, interior.TransformPoint(new Vector3(0f, 0f, PlaneZ)));
			if (!plane.Raycast(ray, out float d))
			{
				return false;
			}
			position = WorldToPlane(ray.GetPoint(d));
			prevPosition = position;
			ApplyPose();
			return true;
		}

		protected override void OnGrab()
		{
			haveLast = false;
		}

		protected override void StepPhysics(float dt)
		{
			Turn();
		}

		protected override void StepDirect(float dt)
		{
			Turn();
		}

		private void Turn()
		{
			velocity = Vector2.zero;
			angularVelocity = 0f;
			if (!HandActive)
			{
				haveLast = false;
				return;
			}
			Vector2 arm = constrainedPoint - position;
			if (arm.magnitude < 0.08f)
			{
				return;
			}
			float now = Mathf.Atan2(arm.y, arm.x);
			if (haveLast)
			{
				float delta = InteriorMath.DeltaAngleRad(lastHand, now);
				angle += delta;
				if (!pane.Shattered && pane.Open < 1f)
				{
					float turns = Mathf.Max(0.1f, Mod.CrankTurns.Value);
					bool wasOpen = pane.IsOpen;
					pane.SetOpen(pane.Open + Mathf.Abs(delta) / (2f * Mathf.PI * turns));
					sinceClick += Mathf.Abs(delta);
					if (sinceClick >= Mathf.PI / 2f)
					{
						sinceClick = 0f;
						SoundController.PlaySound2D(Sfx.Click, gameObject, 0.5f);
					}
					if (!wasOpen && pane.IsOpen)
					{
						if (Mod.DumpInfo.Value)
						{
							Mod.Log.LogInfo($"Windshield: {pane.Id} wound down far enough to throw through");
						}
						Api.RaiseOpened(pane.Id);
					}
				}
			}
			lastHand = now;
			haveLast = true;
		}
	}
}
