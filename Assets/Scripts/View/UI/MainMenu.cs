using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.View
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        private Button startGame;
        private Button quitGame;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            startGame = root.Q<Button>("start-game");
            quitGame = root.Q<Button>("quit-game");
            startGame.clicked += StartGame;
            quitGame.clicked += QuitGame;
            startGame.Focus();
        }

        private void OnDisable()
        {
            startGame.clicked -= StartGame;
            quitGame.clicked -= QuitGame;
        }

        private void StartGame()
        {
            startGame.SetEnabled(false);
            quitGame.SetEnabled(false);
            startGame.text = "Loading...";
            SceneManager.LoadSceneAsync("Map_RockyTerrain");
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
