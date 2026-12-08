using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SantaRush.Presentation.Editor
{
    /// <summary>
    /// WebGL light budget: the Mobile URP asset (plain Forward) shades at most 4 additional lights per object.
    /// Opens Main.unity and, for every MeshRenderer, counts the point/spot lights whose range sphere intersects
    /// renderer.bounds (the same test URP uses for per-object light culling, conservative for spots).
    /// Menu: SantaRush/World/Validate Light Budget.
    /// Batch: -executeMethod SantaRush.Presentation.Editor.LightBudgetCheck.ValidateLightBudget (exit 0 = ok, 1 = over budget/error).
    /// </summary>
    public static class LightBudgetCheck
    {
        public const int MaxAdditionalLightsPerObject = 4;
        const int ReportCount = 15;

        [MenuItem("SantaRush/World/Validate Light Budget")]
        public static void ValidateLightBudget()
        {
            bool batch = Application.isBatchMode;
            int exitCode = 1;
            try
            {
                if (!batch && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(BuildUtil.MainScenePath, OpenSceneMode.Single);
                Run(out int violations);
                exitCode = violations == 0 ? 0 : 1;
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                exitCode = 1;
            }
            if (batch) EditorApplication.Exit(exitCode);
        }

        /// <summary>Checks the currently open scene(s). Returns the maximum light count on any renderer.</summary>
        public static int Run(out int violations)
        {
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(l => l.isActiveAndEnabled && (l.type == LightType.Point || l.type == LightType.Spot) && l.range > 0f && l.intensity > 0f)
                .ToArray();

            var results = new List<(MeshRenderer renderer, List<Light> hits)>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.gameObject.layer == 5 || r.GetComponentInParent<Canvas>() != null) continue;   // UI / world-space text
                var b = r.bounds;
                var hits = new List<Light>();
                foreach (var l in lights)
                    if (b.SqrDistance(l.transform.position) <= l.range * l.range) hits.Add(l);
                results.Add((r, hits));
            }

            results.Sort((a, c) => c.hits.Count.CompareTo(a.hits.Count));
            violations = results.Count(x => x.hits.Count > MaxAdditionalLightsPerObject);
            int max = results.Count > 0 ? results[0].hits.Count : 0;

            var sb = new StringBuilder();
            sb.AppendLine($"[LightBudget] {lights.Length} point/spot lights, {results.Count} mesh renderers, max {max} lights per renderer, " +
                          $"{violations} renderer(s) over the limit of {MaxAdditionalLightsPerObject}.");
            foreach (var g in lights.GroupBy(l => l.name).OrderBy(g => g.Key))
                sb.AppendLine($"  light '{g.Key}' x{g.Count()} range {string.Join("/", g.Select(l => l.range.ToString("0.#")).Distinct())}");
            sb.AppendLine("  worst renderers:");
            foreach (var (renderer, hits) in results.Take(ReportCount))
                sb.AppendLine($"  {hits.Count} {(hits.Count > MaxAdditionalLightsPerObject ? "OVER " : "")}{PathOf(renderer.transform)} " +
                              $"size {renderer.bounds.size:F1} <- {string.Join(", ", hits.Select(h => PathOf(h.transform)))}");

            if (violations > 0) Debug.LogError(sb.ToString());
            else Debug.Log(sb.ToString());
            return max;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
