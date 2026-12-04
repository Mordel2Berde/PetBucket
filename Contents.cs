using System.Collections.Generic;
using UnityEngine;

namespace PetBucket
{
	/// <summary>
	/// Shows three pieces of the selected food in the bucket held in hand.
	///
	/// Added to the "attach" child of the bucket prefab, which is what the game instantiates in the
	/// hand. It reads the food the carrier publishes for the attraction (see <see cref="Lure"/>), so
	/// every player sees the content, and the bucket is empty when there is no food to lure with.
	///
	/// The food visual is taken like item stands do: the "attach" object of the food prefab, of which
	/// only the meshes are copied. Colliders or rigidbodies would disturb the bucket's pendulum.
	/// The pieces are parented to the bucket mesh, so they follow the swing and the handle rotation.
	/// </summary>
	internal class BucketContents : MonoBehaviour
	{
		private const float Radius = 0.04f;
		private static readonly Dictionary<int, List<Piece>> Templates = new Dictionary<int, List<Piece>>();

		private struct Piece
		{
			public Mesh Mesh;
			public Material[] Materials;
			public Matrix4x4 Local;
		}

		private Player? _player;
		private Transform? _mesh;
		private GameObject? _content;
		private int _shown;
		private int _version = -1;
		private float _nextCheck;

		private void Start()
		{
			_player = GetComponentInParent<Player>();
			_mesh = transform.Find("equiped/default");
		}

		private void Update()
		{
			if (Time.time < _nextCheck || _player == null || _mesh == null)
				return;
			_nextCheck = Time.time + 0.25f;
			int food = Lure.LureOf(_player);
			if (food != _shown || FoodLooks.Version != _version)
				Show(food);
		}

		private void Show(int food)
		{
			_shown = food;
			_version = FoodLooks.Version;
			if (_content != null)
				Destroy(_content);
			_content = null;
			FoodLook? look = food != 0 ? FoodLooks.Get(food) : null;
			List<Piece>? pieces = food != 0 ? TemplateOf(food) : null;
			if (look == null || pieces == null || pieces.Count == 0 || _mesh == null)
				return;
			int count = look.Count.Value;
			if (count <= 0)
				return;

			// Under the bucket mesh (scaled by BucketScale): undo that scale to work in meters.
			Bounds bounds = Bucket.MeshBounds;
			float s = Mathf.Max(Plugin.BucketScale.Value, 0.01f);
			_content = new GameObject("PetBucket_content");
			_content.layer = _mesh.gameObject.layer;
			Transform root = _content.transform;
			root.SetParent(_mesh, false);
			root.localPosition = new Vector3(0f, bounds.max.y + look.Height.Value / s, 0f);
			root.localScale = Vector3.one / s;

			Quaternion own = Quaternion.Euler(look.RotX.Value, look.RotY.Value, look.RotZ.Value);
			float radius = count == 1 ? 0f : Radius;
			for (int i = 0; i < count; i++)
			{
				// Pieces spread in a circle, each one turned like the others relative to the center.
				Quaternion around = Quaternion.Euler(0f, i * 360f / count, 0f);
				var pile = new GameObject("food");
				pile.layer = _content.layer;
				Transform t = pile.transform;
				t.SetParent(root, false);
				t.localPosition = around * new Vector3(radius, i * 0.01f, 0f);
				t.localRotation = around * own;
				t.localScale = Vector3.one * look.Scale.Value;
				foreach (Piece piece in pieces)
				{
					var go = new GameObject(piece.Mesh.name);
					go.layer = _content.layer;
					Transform pt = go.transform;
					pt.SetParent(t, false);
					pt.localPosition = piece.Local.GetColumn(3);
					pt.localRotation = piece.Local.rotation;
					pt.localScale = piece.Local.lossyScale;
					go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
					go.AddComponent<MeshRenderer>().sharedMaterials = piece.Materials;
				}
			}
		}

		/// <summary>
		/// Meshes of the food, relative to the food prefab root. Cached per food.
		/// Like item stands: the "attach" object. Foods without one (they cannot go on a stand) fall
		/// back on the model seen on the ground: the meshes of the prefab itself.
		/// </summary>
		private static List<Piece>? TemplateOf(int food)
		{
			if (Templates.TryGetValue(food, out List<Piece> cached))
				return cached;
			if (ObjectDB.instance == null)
				return null;
			GameObject prefab = ObjectDB.instance.GetItemPrefab(food);
			if (prefab == null)
				return null;
			var pieces = new List<Piece>();
			GameObject? attach = ItemStand.GetAttachPrefab(prefab);
			if (attach != null)
				Collect(prefab.transform, attach.transform, pieces);
			if (pieces.Count == 0)
			{
				Collect(prefab.transform, prefab.transform, pieces);
				Plugin.Logger.LogInfo($"{prefab.name}: no \"attach\" visual, using the ground model ({pieces.Count} meshes).");
			}
			Templates[food] = pieces;
			return pieces;
		}

		private static void Collect(Transform prefabRoot, Transform source, List<Piece> pieces)
		{
			// Lower levels of detail would be drawn on top of the main one.
			var lowLods = new HashSet<Renderer>();
			foreach (LODGroup group in source.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] lods = group.GetLODs();
				for (int i = 1; i < lods.Length; i++)
					foreach (Renderer r in lods[i].renderers)
						if (r != null)
							lowLods.Add(r);
			}
			Matrix4x4 toRoot = prefabRoot.worldToLocalMatrix;
			foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
			{
				if (lowLods.Contains(renderer) || (source == prefabRoot && UnderAttachChild(renderer.transform, prefabRoot)))
					continue;
				Mesh? mesh = renderer switch
				{
					MeshRenderer => renderer.GetComponent<MeshFilter>()?.sharedMesh,
					SkinnedMeshRenderer skinned => skinned.sharedMesh,
					_ => null, // particles, lines, trails
				};
				if (mesh == null)
					continue;
				pieces.Add(new Piece
				{
					Mesh = mesh,
					Materials = renderer.sharedMaterials,
					Local = toRoot * renderer.transform.localToWorldMatrix,
				});
			}
		}

		/// <summary>True under an "attach..." child (hand, back...): not part of the ground model.</summary>
		private static bool UnderAttachChild(Transform t, Transform root)
		{
			for (; t != null && t != root; t = t.parent)
				if (t.name.StartsWith("attach"))
					return true;
			return false;
		}
	}
}
