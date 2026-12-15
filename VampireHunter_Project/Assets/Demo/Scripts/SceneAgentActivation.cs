using UnityEngine;
using UnityEngine.AI;

// NavMeshSurface registers the baked data at -102. Native agents otherwise wake before it.
[DefaultExecutionOrder(-101)]
public sealed class SceneAgentActivation : MonoBehaviour
{
    void Awake()
    {
        var agent = GetComponent<NavMeshAgent>();
        agent.enabled = true;
        if (!agent.isOnNavMesh) Debug.LogError("Navigation unavailable at spawn: " + name, this);
    }
}
