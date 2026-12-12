using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class SceneExit : MonoBehaviour
{
    [SerializeField] private string destinationScene;
    [SerializeField] private string destinationSpawn;
    [SerializeField] private InspectionMission previousMission;
    [SerializeField] private string nextMissionId;
    private bool loading;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (loading || !other.attachedRigidbody ||
            !other.attachedRigidbody.TryGetComponent<AriMovement>(out _))
            return;

        loading = true;
        if (previousMission && previousMission.IsComplete && !string.IsNullOrEmpty(nextMissionId))
            MissionRepository.BeginDialogueMission(nextMissionId);
        string sceneName = destinationScene;
        if (!string.IsNullOrEmpty(destinationSpawn))
            MoveAriOnArrival(sceneName, destinationSpawn);

        SceneManager.LoadSceneAsync(sceneName);
    }

    private static void MoveAriOnArrival(string sceneName, string spawnName)
    {
        SceneManager.sceneLoaded += MoveAri;

        void MoveAri(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName)
                return;

            SceneManager.sceneLoaded -= MoveAri;
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject spawn = System.Array.Find(roots, root => root.name == spawnName);
            if (!spawn)
            {
                Debug.LogWarning($"Spawn point '{spawnName}' is missing from scene '{sceneName}'.");
                return;
            }

            foreach (GameObject root in roots)
            {
                var ari = root.GetComponentInChildren<AriMovement>();
                if (!ari)
                    continue;

                var body = ari.GetComponent<Rigidbody2D>();
                body.position = spawn.transform.position;
                return;
            }
        }
    }
}
