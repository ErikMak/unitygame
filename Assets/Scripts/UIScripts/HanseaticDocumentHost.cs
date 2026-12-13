using UnityEngine;
using UnityEngine.UIElements;

internal sealed class HanseaticDocumentHost : MonoBehaviour
{
    private UIDocument document;
    private VisualElement content;
    private bool fillViewport;

    public void Bind(UIDocument uiDocument, VisualElement view, bool stretchToViewport = false)
    {
        document = uiDocument;
        content = view;
        fillViewport = stretchToViewport;
        AttachView();
    }

    private void LateUpdate() => AttachView();

    // Unity can recreate the document root when active panels change during a scene load.
    private void AttachView()
    {
        VisualElement root = document != null ? document.rootVisualElement : null;
        if (root == null || content == null || content.parent == root)
            return;

        if (fillViewport)
        {
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
        }
        root.pickingMode = PickingMode.Ignore;
        root.Add(content);
    }
}
