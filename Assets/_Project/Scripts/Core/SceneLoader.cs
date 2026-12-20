using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Game";
    [SerializeField] private string fatherSceneName;

    public void LoadGameScene()
    {
        LoadStory(StoryId.Arthur);
    }

    internal void LoadStory(StoryId story)
    {
        string sceneName = story == StoryId.Father && !string.IsNullOrWhiteSpace(fatherSceneName)
            ? fatherSceneName
            : gameSceneName;
        ChapterSceneSetup.SelectNextStory(story);
        LoadScene(sceneName);
    }

    public void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("SceneLoader was asked to load an empty scene name.", this);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }
}
