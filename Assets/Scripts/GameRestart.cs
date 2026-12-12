using UnityEngine.SceneManagement;

internal static class GameRestart
{
    internal static void ResetToPrologue()
    {
        MissionRepository.ResetAllGameData();
        SceneManager.LoadSceneAsync("Prologue");
    }
}
