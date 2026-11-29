using System.Collections.Generic;
using HalfGripTools;
using UnityEngine;

namespace WindshieldFramework
{
	/// <summary>
	/// The player car's glass, split into panes. One lives on the player car in a race. It hides the car's own single glass
	/// mesh and draws each pane with its own mesh instead, in the same material. It also owns the door cranks and answers the
	/// API's questions about the panes.
	/// </summary>
	internal class Glasshouse : MonoBehaviour
	{
		public static Glasshouse Current;

		public readonly List<Pane> Panes = new List<Pane>();

		internal CarControllerNew Car;
		internal Camera WorldCamera;
		internal Camera InteriorCamera;
		internal Transform Interior;

		private CarSkinController skins;
		private MeshRenderer glass;
		private bool gameWantsGlass = true;
		private CameraSwitch cameraSwitch;
		private bool? cockpitView;
		private float checkAt;
		private readonly List<Crank> cranks = new List<Crank>();
		private Wipers wipers;

		/// <summary>This race's weather, if the scene has any.</summary>
		internal WeatherProfile Weather;

		/// <summary>Rain or snow on the glass.</summary>
		internal bool Wet => Weather != null && (Weather.rain || Weather.snow);

		/// <summary>A night race: the weather has the headlights on.</summary>
		internal bool Night => Weather != null && Weather.headlightsActive;

		private static WeatherProfile CurrentWeather()
		{
			WeatherController controller = Object.FindFirstObjectByType<WeatherController>();
			if (controller != null && controller.activeProfile != null)
			{
				return controller.activeProfile;
			}
			return WeatherGrip.Current != null ? WeatherGrip.Current : RunState.ActiveWeather;
		}

		/// <summary>Puts a glasshouse on the player car in this scene if there is one and it has none.</summary>
		public static void Ensure()
		{
			if (Net.InRoom)
			{
				return;
			}
			if (Current != null && Current.isActiveAndEnabled)
			{
				return;
			}
			foreach (CarControllerNew cc in Object.FindObjectsByType<CarControllerNew>(FindObjectsSortMode.None))
			{
				if (cc.isPlayer && cc.GetComponent<Glasshouse>() == null)
				{
					cc.gameObject.AddComponent<Glasshouse>();
					return;
				}
			}
		}

		private void Start()
		{
			Car = GetComponent<CarControllerNew>();
			skins = GetComponent<CarSkinController>();
			WorldCamera = Car != null ? Car.fpvCamera : null;
			InteriorCamera = Car != null ? Car.interiorCamera : null;
			Interior = InteriorCamera != null && InteriorCamera.transform.parent != null ? InteriorCamera.transform.parent.parent : null;
			Current = this;
			Build();
		}

		private MeshRenderer ActiveGlass()
		{
			if (skins == null || skins.windshields == null)
			{
				return null;
			}
			foreach (MeshRenderer r in skins.windshields)
			{
				if (r != null && r.gameObject.activeInHierarchy)
				{
					return r;
				}
			}
			return null;
		}

		private void Build()
		{
			Clear();
			glass = ActiveGlass();
			if (glass == null)
			{
				Mod.Log.LogWarning("Windshield: the player car has no glass showing, so there are no windows to work");
				return;
			}
			MeshFilter filter = glass.GetComponent<MeshFilter>();
			bool readLive = filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable;
			if (filter == null || filter.sharedMesh == null || !GlassMesh.Read(filter.sharedMesh, out List<Vector3> vertices, out List<Vector2> uvs, out List<int> triangles))
			{
				Mod.Log.LogWarning($"Windshield: the glass mesh '{(filter && filter.sharedMesh ? filter.sharedMesh.name : "none")}' is not one this version knows and cannot be read, so its windows stay whole");
				return;
			}
			Weather = CurrentWeather();
			if (GlassLook.Enabled)
			{
				GlassLook.Prepare(glass.sharedMaterial, Night);
			}
			foreach (KeyValuePair<string, List<int>> pane in GlassMesh.Split(vertices, triangles, glass.transform, transform))
			{
				var corners = new List<Vector3>();
				var cornerUvs = new List<Vector2>();
				foreach (int t in pane.Value)
				{
					for (int k = 0; k < 3; k++)
					{
						int v = triangles[t * 3 + k];
						corners.Add(vertices[v]);
						cornerUvs.Add(v < uvs.Count ? uvs[v] : Vector2.zero);
					}
				}
				var made = new Pane(pane.Key, glass.transform, transform, glass.sharedMaterials, glass.gameObject.layer, corners, cornerUvs)
				{
					Windable = pane.Key == Pane.FrontLeft || pane.Key == Pane.FrontRight || pane.Key == Pane.RearLeft || pane.Key == Pane.RearRight
				};
				Panes.Add(made);
			}
			gameWantsGlass = glass.enabled;
			glass.enabled = false;
			if (readLive)
			{
				AddCockpitTwins(filter.sharedMesh);
			}
			cameraSwitch = Object.FindFirstObjectByType<CameraSwitch>();
			cockpitView = null;

			// Cranks go on the front doors, the ones the driver can reach and see.
			foreach (Pane p in Panes)
			{
				if (p.Id == Pane.FrontLeft || p.Id == Pane.FrontRight)
				{
					Crank crank = Crank.Create(this, p);
					if (crank != null)
					{
						cranks.Add(crank);
					}
				}
			}
			AmmoLoss.Attach(this);
			Pane front = Find(Pane.Windshield);
			if (front != null && Mod.WiperMode.Value != WiperMode.Off)
			{
				wipers = Wipers.Create(this, front, glass.transform);
			}
			if (Mod.DumpInfo.Value)
			{
				var names = new List<string>();
				foreach (Pane p in Panes)
				{
					names.Add($"{p.Id} at {p.Centre}");
				}
				Mod.Log.LogInfo($"Windshield: glass '{filter.sharedMesh.name}' split into {Panes.Count} panes: {string.Join(", ", names)}; {cranks.Count} cranks; wipers {(wipers != null ? "fitted" : "none")}; weather '{(Weather ? Weather.name : "none")}'{(Wet ? ", wet" : "")}{(Night ? ", night" : "")}; interior '{(Interior ? Interior.name : "none")}'");
			}
		}

		// A mod body's glass, read live: the stock glass it stands in for is drawn in the cockpit view instead (see Pane.Twin).
		private void AddCockpitTwins(Mesh bodyGlass)
		{
			if (!GlassMesh.Stock(bodyGlass.bounds, glass.gameObject.name, out List<Vector3> vertices, out List<Vector2> uvs, out List<int> triangles, out string stock))
			{
				if (Mod.DumpInfo.Value)
				{
					Mod.Log.LogInfo($"Windshield: no stock glass near '{bodyGlass.name}', so the cockpit shows the body's own");
				}
				return;
			}
			int n = 0;
			foreach (KeyValuePair<string, List<int>> pane in GlassMesh.Split(vertices, triangles, glass.transform, transform))
			{
				Pane outside = Find(pane.Key);
				if (outside == null)
				{
					continue;
				}
				var corners = new List<Vector3>();
				var cornerUvs = new List<Vector2>();
				foreach (int t in pane.Value)
				{
					for (int k = 0; k < 3; k++)
					{
						int v = triangles[t * 3 + k];
						corners.Add(vertices[v]);
						cornerUvs.Add(v < uvs.Count ? uvs[v] : Vector2.zero);
					}
				}
				outside.SetTwin(new Pane(pane.Key, glass.transform, transform, glass.sharedMaterials, glass.gameObject.layer, corners, cornerUvs));
				n++;
			}
			if (Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: the cockpit view draws the stock glass ('{stock}') for {n} panes, to fit the interior's openings");
			}
		}

		private void Clear()
		{
			foreach (Pane p in Panes)
			{
				p.Destroy();
			}
			Panes.Clear();
			foreach (Crank c in cranks)
			{
				if (c != null)
				{
					Object.Destroy(c.gameObject);
				}
			}
			cranks.Clear();
			if (wipers != null)
			{
				Object.Destroy(wipers);
				wipers = null;
			}
			if (glass != null)
			{
				glass.enabled = gameWantsGlass;
			}
		}

		/// <summary>
		/// The game shows or hides the car's glass (it hides it in the cockpit view, where it has no windows to look through). The
		/// panes are the windows now, so they stay: the game's choice is only remembered, to give its glass back when we go.
		/// </summary>
		internal void GameSetGlass(MeshRenderer renderer, bool show)
		{
			if (renderer != glass)
			{
				return;
			}
			gameWantsGlass = show;
			glass.enabled = false;
		}

		private void LateUpdate()
		{
			// The cockpit view: zoomed in, and the driver's camera (not the outside one) on.
			bool inCockpit = cameraSwitch != null ? cameraSwitch.isZoomIn && (WorldCamera == null || WorldCamera.enabled) : !gameWantsGlass;
			if (cockpitView != inCockpit)
			{
				cockpitView = inCockpit;
				foreach (Pane p in Panes)
				{
					p.SetCockpit(inCockpit);
				}
			}
			if (glass != null && glass.enabled)
			{
				// The game turned its own glass back on (leaving the cockpit view): it stays off under the panes.
				GameSetGlass(glass, true);
			}
			if (Time.unscaledTime >= checkAt)
			{
				checkAt = Time.unscaledTime + 1f;
				MeshRenderer now = ActiveGlass();
				if (now != glass && now != null)
				{
					Mod.Log.LogInfo("Windshield: the car's body changed, so its glass is split again");
					Build();
				}
			}
		}

		public Pane Find(string id)
		{
			foreach (Pane p in Panes)
			{
				if (p.Id == id)
				{
					return p;
				}
			}
			return null;
		}

		/// <summary>The nearest pane of glass still standing along a ray, within <paramref name="within"/>.</summary>
		public Pane GlassAlong(Ray ray, float within, out float distance)
		{
			Pane best = null;
			distance = -1f;
			foreach (Pane p in Panes)
			{
				float d = p.HitGlass(ray);
				if (d >= 0f && d <= within && (best == null || d < distance))
				{
					best = p;
					distance = d;
				}
			}
			return best;
		}

		/// <summary>The side window (or, with <paramref name="front"/>, the windshield) whose opening a point of the view (viewport, 0 to 1) looks out through, or null.</summary>
		public Pane OpeningAt(Vector2 viewport, bool sides, bool front)
		{
			if (WorldCamera == null)
			{
				return null;
			}
			Ray ray = WorldCamera.ViewportPointToRay(viewport);
			Pane best = null;
			float bestD = float.MaxValue;
			foreach (Pane p in Panes)
			{
				if (p.IsSide ? !sides : !(front && p.Id == Pane.Windshield))
				{
					continue;
				}
				float d = p.HitOpening(ray);
				if (d >= 0f && d < bestD)
				{
					best = p;
					bestD = d;
				}
			}
			return best;
		}

		/// <summary>Breaks a pane. Only a pane the driver broke themselves costs health; everything else breaks for free.</summary>
		public void Shatter(Pane pane, bool byPlayer)
		{
			if (pane == null || pane.Shattered)
			{
				return;
			}
			pane.Shatter();
			SoundController.PlaySound2D(Sfx.Shatter, gameObject, 0.8f);
			float damage = Mathf.Max(0f, Mod.ShatterDamage.Value);
			if (byPlayer && damage > 0f && Car != null && Car.carLink != null)
			{
				Car.carLink.TakeCrashDamage(damage, true, DamageKind.Other);
			}
			if (Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: {pane.Id} shattered {(byPlayer ? $"by your own shot, {damage} damage" : "by something else, no damage")}");
			}
			Api.RaiseShattered(pane.Id, byPlayer);
		}

		internal void Remove()
		{
			Destroy(this);
		}

		private void OnDestroy()
		{
			Clear();
			if (Current == this)
			{
				Current = null;
			}
		}
	}

	/// <summary>Reading the glass mesh's triangles and splitting them into panes.</summary>
	internal static class GlassMesh
	{
		public static bool Read(Mesh mesh, out List<Vector3> vertices, out List<Vector2> uvs, out List<int> triangles)
		{
			vertices = new List<Vector3>();
			uvs = new List<Vector2>();
			triangles = new List<int>();
			if (mesh.isReadable)
			{
				mesh.GetVertices(vertices);
				mesh.GetUVs(0, uvs);
				for (int s = 0; s < mesh.subMeshCount; s++)
				{
					triangles.AddRange(mesh.GetTriangles(s));
				}
				return triangles.Count >= 3;
			}
			// The game's own glass is not readable: use the copy baked from the game's files.
			foreach (BakedGlass.Entry e in BakedGlass.All)
			{
				if (e.Name != mesh.name || e.VertexCount != mesh.vertexCount)
				{
					continue;
				}
				Vector3 ext = mesh.bounds.extents;
				Vector3 want = new Vector3(e.Extent[0], e.Extent[1], e.Extent[2]);
				if ((ext - want).magnitude > 0.05f * Mathf.Max(want.magnitude, 1e-6f))
				{
					continue;
				}
				for (int i = 0; i + 2 < e.Vertices.Length; i += 3)
				{
					vertices.Add(new Vector3(e.Vertices[i], e.Vertices[i + 1], e.Vertices[i + 2]));
				}
				for (int i = 0; i + 1 < e.Uvs.Length; i += 2)
				{
					uvs.Add(new Vector2(e.Uvs[i], e.Uvs[i + 1]));
				}
				triangles.AddRange(e.Triangles);
				return true;
			}
			return false;
		}

		/// <summary>The baked stock glass whose bounds are nearest these (a mod body's glass on the same transform), if any is close.</summary>
		public static bool Stock(Bounds bounds, string objectName, out List<Vector3> vertices, out List<Vector2> uvs, out List<int> triangles, out string name)
		{
			vertices = new List<Vector3>();
			uvs = new List<Vector2>();
			triangles = new List<int>();
			name = null;
			BakedGlass.Entry best = null;
			float bestD = float.MaxValue;
			// A body swaps the mesh on the stock glass's own object, so the stock mesh is the one named after it (when there is one).
			bool byName = System.Array.Exists(BakedGlass.All, e => e.Name == objectName);
			foreach (BakedGlass.Entry e in BakedGlass.All)
			{
				if (byName && e.Name != objectName)
				{
					continue;
				}
				var c = new Vector3(e.Center[0], e.Center[1], e.Center[2]);
				var x = new Vector3(e.Extent[0], e.Extent[1], e.Extent[2]);
				float d = ((bounds.center - c).magnitude + (bounds.extents - x).magnitude) / Mathf.Max(x.magnitude, 1e-6f);
				if (d < bestD)
				{
					bestD = d;
					best = e;
				}
			}
			// Within half its size, all told: the same glasshouse, reshaped.
			if (best == null || bestD > 0.5f)
			{
				return false;
			}
			for (int i = 0; i + 2 < best.Vertices.Length; i += 3)
			{
				vertices.Add(new Vector3(best.Vertices[i], best.Vertices[i + 1], best.Vertices[i + 2]));
			}
			for (int i = 0; i + 1 < best.Uvs.Length; i += 2)
			{
				uvs.Add(new Vector2(best.Uvs[i], best.Uvs[i + 1]));
			}
			triangles.AddRange(best.Triangles);
			name = best.Name;
			return true;
		}

		/// <summary>
		/// Splits the glass into panes. A triangle facing sideways belongs to a side window, anything else to the windshield (front
		/// half) or the rear window. On each side, triangles that touch form one window; the one furthest forward is the front door's.
		/// </summary>
		public static Dictionary<string, List<int>> Split(List<Vector3> vertices, List<int> triangles, Transform glass, Transform car)
		{
			int n = triangles.Count / 3;
			var c = new Vector3[vertices.Count];
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			for (int i = 0; i < c.Length; i++)
			{
				c[i] = car.InverseTransformPoint(glass.TransformPoint(vertices[i]));
				min = Vector3.Min(min, c[i]);
				max = Vector3.Max(max, c[i]);
			}
			float eps = (max - min).magnitude * 0.01f;
			float midZ = (min.z + max.z) * 0.5f;

			var kind = new char[n];
			var centre = new Vector3[n];
			// A double-sided glass mesh (a mod body's, like the Dacia's) has every triangle twice, once facing each way. The panes are
			// drawn from both sides anyway, so a twin would only draw the glass twice as solid: it's left out.
			var seen = new HashSet<(Vector3Int, Vector3Int, Vector3Int)>();
			int twins = 0;
			for (int t = 0; t < n; t++)
			{
				Vector3 a = c[triangles[t * 3]], b = c[triangles[t * 3 + 1]], d = c[triangles[t * 3 + 2]];
				if (!seen.Add(Corners(a, b, d)))
				{
					kind[t] = '\0';
					twins++;
					continue;
				}
				Vector3 normal = Vector3.Cross(b - a, d - a);
				normal = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up;
				centre[t] = (a + b + d) / 3f;
				if (Mathf.Abs(normal.x) > 0.6f)
				{
					kind[t] = centre[t].x < 0f ? 'L' : 'R';
				}
				else
				{
					kind[t] = centre[t].z > midZ ? 'W' : 'B';
				}
			}

			// Touching triangles of the same kind: one window.
			var parent = new int[n];
			for (int i = 0; i < n; i++)
			{
				parent[i] = i;
			}
			int Find(int x)
			{
				while (parent[x] != x)
				{
					parent[x] = parent[parent[x]];
					x = parent[x];
				}
				return x;
			}
			for (int i = 0; i < n; i++)
			{
				for (int j = i + 1; j < n; j++)
				{
					if (kind[i] == '\0' || kind[i] != kind[j] || Find(i) == Find(j))
					{
						continue;
					}
					bool touch = false;
					for (int a = 0; a < 3 && !touch; a++)
					{
						for (int b = 0; b < 3 && !touch; b++)
						{
							touch = (c[triangles[i * 3 + a]] - c[triangles[j * 3 + b]]).magnitude < eps;
						}
					}
					if (touch)
					{
						parent[Find(i)] = Find(j);
					}
				}
			}

			if (twins > 0 && Mod.DumpInfo.Value)
			{
				Mod.Log.LogInfo($"Windshield: the glass is double sided, {twins} back-facing triangles left out");
			}

			var panes = new Dictionary<string, List<int>>();
			foreach (char side in new[] { 'L', 'R' })
			{
				var groups = new Dictionary<int, List<int>>();
				for (int t = 0; t < n; t++)
				{
					if (kind[t] == side)
					{
						int root = Find(t);
						if (!groups.TryGetValue(root, out List<int> g))
						{
							groups[root] = g = new List<int>();
						}
						g.Add(t);
					}
				}
				if (groups.Count == 0)
				{
					continue;
				}
				List<int> front = null;
				float frontZ = float.MinValue;
				foreach (List<int> g in groups.Values)
				{
					float z = 0f;
					foreach (int t in g)
					{
						z += centre[t].z;
					}
					z /= g.Count;
					if (z > frontZ)
					{
						frontZ = z;
						front = g;
					}
				}
				var rest = new List<int>();
				foreach (List<int> g in groups.Values)
				{
					if (g != front)
					{
						rest.AddRange(g);
					}
				}
				panes[side == 'L' ? Pane.FrontLeft : Pane.FrontRight] = front;
				if (rest.Count > 0)
				{
					panes[side == 'L' ? Pane.RearLeft : Pane.RearRight] = rest;
				}
			}
			var windshield = new List<int>();
			var rear = new List<int>();
			for (int t = 0; t < n; t++)
			{
				if (kind[t] == 'W')
				{
					windshield.Add(t);
				}
				else if (kind[t] == 'B')
				{
					rear.Add(t);
				}
			}
			if (windshield.Count > 0)
			{
				panes[Pane.Windshield] = windshield;
			}
			if (rear.Count > 0)
			{
				panes[Pane.Rear] = rear;
			}
			return panes;
		}

		// A triangle's corners to the millimetre, in a fixed order, so a triangle and its back-facing twin give the same key.
		private static (Vector3Int, Vector3Int, Vector3Int) Corners(Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3Int A = Vector3Int.RoundToInt(a * 1000f), B = Vector3Int.RoundToInt(b * 1000f), C = Vector3Int.RoundToInt(c * 1000f);
			static bool Less(Vector3Int p, Vector3Int q) => p.x != q.x ? p.x < q.x : p.y != q.y ? p.y < q.y : p.z < q.z;
			if (Less(B, A)) (A, B) = (B, A);
			if (Less(C, B)) (B, C) = (C, B);
			if (Less(B, A)) (A, B) = (B, A);
			return (A, B, C);
		}
	}
}
