using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPFTU.DevAnimationEditer
{
    // Ruina normally renders the distant scenery with a second camera. Project
    // the floor and scenery into the preview camera, using only sprite references
    // from the installed prefab. No MapManager, obstacles or audio are activated.
    internal sealed class KeterStage : IDisposable
    {
        private readonly Transform world;
        private readonly Transform skyline, road;
        private readonly float skyHeight;
        private readonly Sprite shadow;

        internal KeterStage(Transform world)
        {
            this.world = world;
            shadow = ContactShadow();
            var prefab = Resources.Load<GameObject>("Prefabs/LibraryMaps/KETHER_Map");
            if (prefab == null)
            {
                Debug.LogWarning("[BEPFTU.DevAnimationEditer] Keter floor not found.");
                return;
            }
            var scenery = prefab.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(s => s.enabled && s.sprite != null).ToArray();
            var sky = scenery.FirstOrDefault(s => s.name.StartsWith("BG", StringComparison.Ordinal));
            if (sky != null)
            {
                skyline = new GameObject("Keter skyline").transform;
                skyline.SetParent(world, false);
                skyHeight = sky.sprite.bounds.size.y;
                foreach (var layer in scenery.Where(s => s.transform.parent == sky.transform.parent))
                {
                    var pos = layer.transform.localPosition - sky.transform.localPosition;
                    pos.z *= .01f;
                    Place(skyline, layer.sprite, -100 + layer.sortingOrder, pos, layer.transform.localScale);
                }
            }

            road = new GameObject("Keter floor").transform;
            road.SetParent(world, false);
            // Project the foreshortened walkable plane and its vertical front
            // edge separately. Positions are expressed in character heights.
            foreach (var layer in scenery)
            {
                if (layer.name == "Road" || layer.name == "RoadUnder")
                {
                    bool top = layer.name == "Road";
                    var size = layer.sprite.bounds.size;
                    Place(road, layer.sprite, top ? -40 : -41, new Vector3(0, top ? -.48f : -4.22f, 1),
                        new Vector3(17.8f / size.x, (top ? 2.6f : 6.4f) / size.y, 1));
                }
                else if (layer.name.StartsWith("[Prefab]BookPile", StringComparison.Ordinal))
                {
                    var pos = layer.transform.localPosition;
                    if (pos.z <= 0) continue;
                    Place(world, layer.sprite, -30, new Vector3(pos.x / 8.5f, .06f, .5f),
                        layer.transform.localScale / 10f);
                }
            }
        }

        private void Place(Transform parent, Sprite sprite, int order, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(sprite.name) { layer = world.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
        }

        internal void Focus(Camera camera)
        {
            // A long shot can pan beyond the original stage edges. Keep the
            // continuous road under both actors without tiling across the light.
            float cameraX = camera.transform.localPosition.x;
            if (road != null)
            {
                float half = camera.orthographicSize * camera.aspect;
                float margin = Mathf.Max(0f, 8.75f - half);
                road.localScale = new Vector3(Mathf.Max(1f, half / 8.75f), 1, 1);
                road.localPosition = Vector3.right * (cameraX - Mathf.Clamp(cameraX, -margin, margin));
            }
            if (skyline == null) return;
            // The distant stacks pan more slowly than the platform.
            float height = Mathf.Max(1.78f, camera.orthographicSize);
            skyline.localScale = Vector3.one * (height * 2.32f / skyHeight);
            skyline.localPosition = new Vector3(cameraX - Mathf.Clamp(cameraX * .12f, -.4f, .4f), .12f, 3);
        }

        internal void AddShadow(Transform actor)
        {
            Place(actor, shadow, -10, new Vector3(0, -.48f, 0), new Vector3(.9f, .55f, 1));
        }

        private static Sprite ContactShadow()
        {
            var texture = new Texture2D(96, 24, TextureFormat.RGBA32, false);
            for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                {
                    float u = (x + .5f) / 48f - 1f, v = (y + .5f) / 12f - 1f;
                    float a = Mathf.Clamp01(1f - u * u - v * v);
                    texture.SetPixel(x, y, new Color(0, 0, 0, .72f * a * a));
                }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 96, 24), new Vector2(.5f, .5f), 96f, 0, SpriteMeshType.FullRect);
        }

        public void Dispose()
        {
            if (shadow == null) return;
            Object.Destroy(shadow.texture);
            Object.Destroy(shadow);
        }
    }
}
