using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class SceneExit : MonoBehaviour
{
    [SerializeField] private string destinationScene;

    private bool loading;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (loading || !other.attachedRigidbody ||
            !other.attachedRigidbody.TryGetComponent<AriMovement>(out _))
            return;

        loading = true;
        SceneManager.LoadSceneAsync(destinationScene);
    }
}
