using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// A window crank on a front door. What you see is a small 3D crank on the door card, in the round recess the game's door
	/// cards already have below the window: it sits on the door, in perspective, at any speed. What the hand grabs is an
	/// invisible cockpit handle (the cockpit is a flat plane the hand works in) that is moved over the crank's place on the
	/// screen every frame and sized to it. Grab it and circle the cursor round it: every turn winds the window further down,
	/// whichever way, and the 3D crank turns with you.
	/// </summary>
	internal class Crank : Grabbable
	{
		// The cockpit plane the handle lives in, in the interior's space.
		private const float PlaneZ = 0.6f;
		// Used where the door card isn't one we know (a mod's body): this far below the window, with an arm this long.
		private const float FallbackBelowSill = 0.55f;
		private const float FallbackArm = 0.26f;

		private Glasshouse house;
		private Pane pane;
		private InteriorCircleCollider hit;

		// The 3D crank
		private GameObject model;
		private Transform rotor;
		private Transform knob;
		private GameObject patch;
		private Mesh patchMesh;

		private bool haveLast;
		private float sinceClick;

		public static Crank Create(Glasshouse house, Pane pane)
		{
			if (house.Interior == null || house.InteriorCamera == null || house.WorldCamera == null)
			{
				Mod.Log.LogWarning("Windshield: no cockpit or camera found, so the " + pane.Id + " window has no crank");
				return null;
			}
			var go = new GameObject("Crank " + pane.Id);
			go.layer = house.InteriorCamera.gameObject.layer;
			go.transform.SetParent(house.Interior, false);
			go.transform.localPosition = new Vector3(0f, 0f, PlaneZ);

			var collider = go.AddComponent<InteriorCircleCollider>();
			collider.radius = 0.5f;
			collider.hitBoxExpand = 0.1f;
			collider.sortingLayer = 5;

			var crank = go.AddComponent<Crank>();
			crank.house = house;
			crank.pane = pane;
			crank.hit = collider;
			crank.BuildModel();
			return crank;
		}

		private void BuildModel()
		{
			Transform car = house.transform;
			Vector3 boss, tip, inward;
			Transform body;
			int layer;
			if (DoorCards.Find(car, pane.Side, out DoorCards.Door door, out MeshRenderer card, out body))
			{
				boss = door.Boss;
				tip = door.Tip;
				inward = door.Inward;
				layer = card.gameObject.layer;
				BuildPatch(door, card, body);
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: {pane.Id} crank in the door card's recess at {boss} on '{body.name}'");
				}
			}
			else
			{
				body = car;
				inward = new Vector3(-pane.Side, 0f, 0f);
				boss = pane.SillMiddle + Vector3.down * FallbackBelowSill + inward * 0.06f;
				tip = boss + Vector3.back * FallbackArm;
				layer = car.gameObject.layer;
				Mod.Log.LogInfo($"Windshield: this car's door card isn't one the framework knows, so the {pane.Id} crank goes below the window");
			}
			float arm = Mathf.Max(0.1f, (tip - boss).magnitude);

			model = new GameObject("Crank3D " + pane.Id);
			model.layer = layer;
			model.transform.SetParent(body, false);
			model.transform.localPosition = boss + inward * 0.004f;
			// Local z out of the door into the cabin, local y along the printed lever.
			model.transform.localRotation = Quaternion.LookRotation(inward, (tip - boss).normalized);

			Part(model.transform, PrimitiveType.Cylinder, "Escutcheon", new Vector3(0f, 0f, 0.004f), new Vector3(0.16f, 0.004f, 0.16f), true, Parts.Recess);
			rotor = new GameObject("Rotor").transform;
			rotor.gameObject.layer = layer;
			rotor.SetParent(model.transform, false);
			Part(rotor, PrimitiveType.Cylinder, "Boss", new Vector3(0f, 0f, 0.016f), new Vector3(0.075f, 0.012f, 0.075f), true, Parts.Chrome);
			Part(rotor, PrimitiveType.Cube, "Arm", new Vector3(0f, arm * 0.5f, 0.026f), new Vector3(0.036f, arm, 0.014f), false, Parts.Chrome);
			knob = Part(rotor, PrimitiveType.Cylinder, "Knob", new Vector3(0f, arm, 0.06f), new Vector3(0.05f, 0.032f, 0.05f), true, Parts.Knob);
		}

		// A coloured primitive with no collider (it must not stop bullets or the car). Cylinders are turned to stand out of the door.
		private Transform Part(Transform parent, PrimitiveType type, string name, Vector3 at, Vector3 size, bool alongZ, Material material)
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
			r.sharedMaterial = material;
			r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			return p.transform;
		}

		// Plain door card over the printed lever, in the door card's own material: the same texture, light and colour as the door.
		private void BuildPatch(DoorCards.Door door, MeshRenderer card, Transform body)
		{
			patch = new GameObject("CrankPatch " + pane.Id);
			patch.layer = card.gameObject.layer;
			patch.transform.SetParent(body, false);
			var corners = new Vector3[4];
			for (int i = 0; i < 4; i++)
			{
				corners[i] = door.Patch[i] + door.Inward * 0.002f;
			}
			patchMesh = new Mesh { name = "CrankPatch", hideFlags = HideFlags.HideAndDontSave };
			patchMesh.vertices = corners;
			patchMesh.uv = door.PatchUvs;
			// Both faces: whichever way the door card's material culls.
			patchMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
			patchMesh.normals = new[] { door.Inward, door.Inward, door.Inward, door.Inward };
			patchMesh.RecalculateBounds();
			patch.AddComponent<MeshFilter>().sharedMesh = patchMesh;
			MeshRenderer r = patch.AddComponent<MeshRenderer>();
			r.sharedMaterial = card.sharedMaterial;
			r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		protected override void Awake()
		{
			keepPhysicalCursorClose = false;
			isPhysicsControlled = false;
			base.Awake();
		}

		private void LateUpdate()
		{
			if (house == null || pane == null || model == null)
			{
				return;
			}
			rotor.localRotation = Quaternion.Euler(0f, 0f, turned * Mathf.Rad2Deg);
			bool show = Place();
			if (hit.enabled != show && !IsGrabbed)
			{
				hit.enabled = show;
			}
		}

		// How far the crank has turned (radians), as drawn.
		private float turned;
		// The boss on the cockpit plane, this frame.
		private Vector2 bossOnPlane;

		/// <summary>The knob's centre in the 3D crank's space, with the crank turned <paramref name="angle"/>.</summary>
		private Vector3 KnobLocal(float angle) => Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg) * knob.localPosition;

		/// <summary>
		/// Where a world point shows on the cockpit plane. The two cameras render at different sizes, so the point goes from one to
		/// the other by its place in the view (0 to 1), not by pixels.
		/// </summary>
		private bool ToPlane(Vector3 world, out Vector2 onPlane, out Vector3 viewport)
		{
			onPlane = Vector2.zero;
			viewport = house.WorldCamera.WorldToViewportPoint(world);
			if (viewport.z <= 0f)
			{
				return false;
			}
			Ray ray = house.InteriorCamera.ViewportPointToRay(viewport);
			Transform interior = house.Interior;
			var plane = new Plane(interior.forward, interior.TransformPoint(new Vector3(0f, 0f, PlaneZ)));
			if (!plane.Raycast(ray, out float d))
			{
				return false;
			}
			onPlane = WorldToPlane(ray.GetPoint(d));
			return true;
		}

		private bool KnobOnPlane(float angle, out Vector2 onPlane) => ToPlane(model.transform.TransformPoint(KnobLocal(angle)), out onPlane, out _);

		// Puts the grab handle on the black knob, as big as the knob looks. False when the crank is out of view.
		private bool Place()
		{
			if (!ToPlane(model.transform.position, out bossOnPlane, out Vector3 view) || view.x < 0.02f || view.x > 0.98f || view.y < 0.02f || view.y > 0.98f)
			{
				return false;
			}
			if (!KnobOnPlane(turned, out Vector2 knobAt))
			{
				return false;
			}
			// The knob's size on the plane: its centre to a point on its rim.
			float size = 0.2f;
			Vector3 rim = model.transform.TransformPoint(KnobLocal(turned) + Vector3.right * 0.03f);
			if (ToPlane(rim, out Vector2 rimAt, out _))
			{
				size = (rimAt - knobAt).magnitude;
			}
			hit.radius = Mathf.Clamp(size * 2f, 0.12f, 1.5f);
			position = knobAt;
			prevPosition = knobAt;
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

		// The angle of the knob round the boss on the cockpit plane, with the crank turned this far.
		private bool KnobAngle(float crankAngle, out float onPlane)
		{
			onPlane = 0f;
			if (!KnobOnPlane(crankAngle, out Vector2 k))
			{
				return false;
			}
			Vector2 arm = k - bossOnPlane;
			onPlane = Mathf.Atan2(arm.y, arm.x);
			return true;
		}

		// While held, the crank turns so the knob stays under the hand: the door is seen at an angle, so the knob goes round an
		// ellipse on the screen, and the crank angle that puts it nearest the hand is found by a few steps of Newton's method.
		private void Turn()
		{
			velocity = Vector2.zero;
			angularVelocity = 0f;
			if (!HandActive)
			{
				haveLast = false;
				return;
			}
			Vector2 hand = constrainedPoint - bossOnPlane;
			if (hand.magnitude < Mathf.Max(0.03f, hit.radius * 0.3f))
			{
				return;
			}
			float target = Mathf.Atan2(hand.y, hand.x);
			float before = turned;
			float a = turned;
			for (int i = 0; i < 4; i++)
			{
				if (!KnobAngle(a, out float now) || !KnobAngle(a + 0.05f, out float ahead))
				{
					break;
				}
				float error = InteriorMath.DeltaAngleRad(now, target);
				float slope = InteriorMath.DeltaAngleRad(now, ahead) / 0.05f;
				if (Mathf.Abs(slope) < 0.05f)
				{
					break;
				}
				a += Mathf.Clamp(error / slope, -0.6f, 0.6f);
				if (Mathf.Abs(error) < 0.01f)
				{
					break;
				}
			}
			float delta = a - before;
			turned = a;
			angle = 0f;
			if (KnobOnPlane(turned, out Vector2 knobAt))
			{
				position = knobAt;
			}
			if (!haveLast)
			{
				// The first step of a grab only catches the knob up to the hand.
				haveLast = true;
				return;
			}
			if (pane.Shattered || Mathf.Abs(delta) <= 0f)
			{
				return;
			}
			// One way winds the window down, the other back up. Mirrored between the doors, so both feel the same: the knob going
			// over the top towards the front of the car winds down.
			float down = delta * pane.Side * (Mod.ReverseCranks.Value ? -1f : 1f);
			float turns = Mathf.Max(0.1f, Mod.CrankTurns.Value);
			float was = pane.Open;
			float open = Mathf.Clamp01(was + down / (2f * Mathf.PI * turns));
			if (Mathf.Approximately(open, was))
			{
				// Against the stop: fully up or fully down. The crank won't go further.
				turned = before;
				return;
			}
			bool wasOpen = pane.IsOpen;
			pane.SetOpen(open);
			sinceClick += Mathf.Abs(delta);
			if (sinceClick >= Mathf.PI / 2f)
			{
				sinceClick = 0f;
				SoundController.PlaySound2D(Sfx.Click, gameObject, 0.5f);
			}
			if (wasOpen != pane.IsOpen)
			{
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: {pane.Id} wound {(pane.IsOpen ? "down far enough to throw through" : "back up, closed")}");
				}
				if (pane.IsOpen)
				{
					Api.RaiseOpened(pane.Id);
				}
				else
				{
					Api.RaiseClosed(pane.Id);
				}
			}
		}

		private void OnDestroy()
		{
			if (model != null)
			{
				Object.Destroy(model);
			}
			if (patch != null)
			{
				Object.Destroy(patch);
			}
			if (patchMesh != null)
			{
				Object.Destroy(patchMesh);
			}
		}
	}

	/// <summary>The crank's materials: lit like the car around them.</summary>
	internal static class Parts
	{
		private static Material recess, chrome, knob, wiper;

		public static Material Wiper => wiper ??= Make("Wiper", new Color32(26, 26, 28, 255));

		public static Material Recess => recess ??= Make("Crank recess", new Color32(52, 52, 56, 255));

		public static Material Chrome => chrome ??= Make("Crank chrome", new Color32(178, 178, 184, 255));

		public static Material Knob => knob ??= Make("Crank knob", new Color32(40, 32, 30, 255));

		private static Material Make(string name, Color colour)
		{
			Shader s = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			var m = new Material(s) { name = name, hideFlags = HideFlags.HideAndDontSave, color = colour };
			if (m.HasProperty("_BaseColor"))
			{
				m.SetColor("_BaseColor", colour);
			}
			return m;
		}
	}
}
