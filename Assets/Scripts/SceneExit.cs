using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class SceneExit : MonoBehaviour
{
    [SerializeField] private string destinationScene;
    [SerializeField] private string destinationSpawn;
    [SerializeField] private InspectionMission previousMission;
    [SerializeField] private string nextMissionId;
    [SerializeField] private Texture2D nextMissionPortrait;
    [SerializeField] private TextAsset nextMissionDialogueGraph;
    [SerializeField] private TextAsset dialogueTexts;
    [SerializeField] private TextAsset dialogueCharacters;

    private bool loading;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (loading || !other.attachedRigidbody ||
            !other.attachedRigidbody.TryGetComponent<AriMovement>(out _))
            return;

        loading = true;
        bool announceNextMission = previousMission && previousMission.IsComplete;
        string sceneName = destinationScene;
        AsyncOperation transition = SceneManager.LoadSceneAsync(sceneName);
        if (!string.IsNullOrEmpty(destinationSpawn))
            MoveAriOnArrival(sceneName, destinationSpawn);

        if (announceNextMission && MissionCatalog.TryGet(nextMissionId, out var nextMission))
        {
            Texture2D portrait = nextMissionPortrait;
            var dialogue = MissionDialogue.Load(nextMissionDialogueGraph, dialogueTexts, dialogueCharacters);
            transition.completed += _ => ShowMissionIntro(sceneName, nextMission, portrait, dialogue);
        }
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

    private static void ShowMissionIntro(string sceneName, MissionCatalog.Definition mission, Texture2D portrait,
        MissionDialogue dialogue)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.isLoaded)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var controls = root.GetComponentInChildren<AriTouchControls>();
            if (!controls || !controls.isActiveAndEnabled)
                continue;

            controls.ShowMissionIntro(mission, portrait, dialogue);
            return;
        }
    }
}
