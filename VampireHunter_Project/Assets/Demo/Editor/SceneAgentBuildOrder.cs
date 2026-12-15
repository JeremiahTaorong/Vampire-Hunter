using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

internal sealed class SceneAgentBuildOrder : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || (scene.path != Room01PlayEntry.OrbitPrologue &&
            scene.path != CourtyardLibraryConnection.FormalPath)) return;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var agent in root.GetComponentsInChildren<NavMeshAgent>())
        {
            if (!agent.enabled || !agent.gameObject.activeInHierarchy) continue;
            agent.enabled = false;
            agent.gameObject.AddComponent<SceneAgentActivation>();
        }
    }
}
