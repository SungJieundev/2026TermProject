using UnityEngine;
using UnityEngine.UI;

public sealed class GravityTutorial : MonoBehaviour
{
    [System.Serializable]
    private class TutorialStep
    {
        public float showAtX;
        public string title;
        [TextArea(2, 6)] public string body;
    }

    [SerializeField] private GameObject panel;
    [SerializeField] private Text titleText;
    [SerializeField] private Text bodyText;
    [Tooltip("Enter steps in the order the player reaches them.")]
    [SerializeField] private TutorialStep[] steps = new TutorialStep[0];

    private int nextStep;

    public bool ContinueRequested { get; private set; }

    public bool TryShowStep(float playerX)
    {
        if (nextStep >= steps.Length || playerX < steps[nextStep].showAtX)
            return false;

        TutorialStep step = steps[nextStep];
        nextStep++;

        titleText.text = step.title;
        bodyText.text = step.body;
        ContinueRequested = false;
        panel.SetActive(true);
        return true;
    }

    public void ContinueFromButton()
    {
        if (panel.activeSelf)
            ContinueRequested = true;
    }

    public void HidePanel()
    {
        ContinueRequested = false;
        panel.SetActive(false);
    }

    public void ResetSteps()
    {
        nextStep = 0;
        HidePanel();
    }
}
