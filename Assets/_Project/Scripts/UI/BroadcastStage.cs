using UnityEngine;

namespace ArknightsPlinko.UI
{
    // One world-space surface for both cameras. The floor follows the lane when panning.
    internal static class BroadcastStage
    {
        public static void Install(Camera camera, float origin, float ground, float length)
        {
            if (camera == null || !camera.gameObject.scene.isLoaded) return;
            var backdrop = Resources.Load<Sprite>("Broadcast/Arena");
            if (backdrop == null) return;

            foreach (var root in camera.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "BattleLaneEnvironment") continue;
                var surface = root.GetComponent<SpriteRenderer>();
                if (surface == null)
                {
                    foreach (var legacy in root.GetComponentsInChildren<SpriteRenderer>())
                        legacy.enabled = false;
                    surface = root.AddComponent<SpriteRenderer>();
                    root.layer = LayerMask.NameToLayer("BattleBackground");
                    surface.sortingOrder = -90;
                }

                var position = camera.transform.position;
                position.y = ground + 1.98f;
                camera.transform.position = position;
                float height = camera.orthographicSize * 2;
                root.transform.position = new Vector3(origin + length * .5f, position.y, 0f);
                surface.sprite = backdrop;
                surface.drawMode = SpriteDrawMode.Simple;
                // Continue the floor under the slightly taller tactical-camera frustum.
                if (root.transform.Find("FloorEdge") == null)
                {
                    var edge = new GameObject("FloorEdge");
                    edge.layer = root.layer;
                    edge.transform.SetParent(root.transform, false);
                    edge.transform.localPosition = Vector3.down * backdrop.bounds.size.y;
                    var reflection = edge.AddComponent<SpriteRenderer>();
                    reflection.sprite = backdrop;
                    reflection.flipY = true;
                    reflection.sortingOrder = -91;
                }
                float width = Mathf.Max(length + 16f, height * backdrop.bounds.size.x / backdrop.bounds.size.y);
                root.transform.localScale = new Vector3(width / backdrop.bounds.size.x, height / backdrop.bounds.size.y, 1);
                return;
            }
        }
    }
}
