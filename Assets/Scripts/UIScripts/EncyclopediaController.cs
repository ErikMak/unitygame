using System;
using UnityEngine;
using UnityEngine.UIElements;
using static HanseaticDocument;

public sealed class EncyclopediaController : MonoBehaviour
{
    [Serializable] private sealed class Article
    {
        public string title;
        public string image;
        public string description;
    }

    [Serializable] private sealed class ArticleCollection
    {
        public Article[] entries;
    }

    private HanseaticDocument document;
    private Article[] articles;
    private Button[] terms;
    private int selected;

    private void Start()
    {
        TextAsset data = Resources.Load<TextAsset>("Hanseatic/Encyclopedia/Articles");
        articles = JsonUtility.FromJson<ArticleCollection>(data.text).entries;
        document = new HanseaticDocument(transform, "Encyclopedia", 200);
        VisualElement root = document.Root;
        foreach (string edge in new[] { "top", "bottom" })
        {
            Art(root.Q(edge + "-border-first"), "Encyclopedia/Border");
            Art(root.Q(edge + "-border-last"), "Encyclopedia/Border");
        }
        Art(root.Q("list-decoration-top"), "Encyclopedia/ListDecoration");
        Art(root.Q("list-decoration-bottom"), "Encyclopedia/ListDecoration");
        Art(root.Q("heading-left"), "Encyclopedia/TitleDecoration");
        Art(root.Q("heading-right"), "Encyclopedia/TitleDecoration");
        Art(root.Q("close-icon"), "Encyclopedia/Close");
        Art(root.Q("previous-icon"), "Encyclopedia/Caret");
        Art(root.Q("next-icon"), "Encyclopedia/Caret");

        terms = new Button[articles.Length];
        for (int i = 0; i < articles.Length; i++)
        {
            int index = i;
            Button term = new(() => Select(index)) { text = articles[i].title };
            term.AddToClassList("term");
            foreach (string side in new[] { "left", "right" })
            {
                VisualElement marker = new() { pickingMode = PickingMode.Ignore };
                marker.AddToClassList("term-marker");
                marker.AddToClassList("term-marker-" + side);
                Art(marker, "Encyclopedia/ActiveMarker");
                term.Add(marker);
            }
            terms[i] = term;
            root.Q<ScrollView>("terms").Add(term);
        }
        root.Q<Button>("CloseEncyclopediaButton").clicked += EncyclopediaNavigation.Close;
        root.Q<Button>("PreviousSlideButton").clicked += () => Select(selected - 1);
        root.Q<Button>("NextSlideButton").clicked += () => Select(selected + 1);
        root.RegisterCallback<NavigationCancelEvent>(evt =>
        {
            EncyclopediaNavigation.Close();
            evt.StopPropagation();
        });
        Select(0);
        root.Q<Button>("CloseEncyclopediaButton").schedule.Execute(() => root.Q<Button>("CloseEncyclopediaButton").Focus());
    }

    private void Select(int index)
    {
        selected = Mathf.Clamp(index, 0, articles.Length - 1);
        Article article = articles[selected];
        VisualElement root = document.Root;
        root.Q<Label>("article-title").text = article.title;
        root.Q<Label>("article-description").text = article.description;
        Art(root.Q("article-image"), article.image);
        root.Q<ScrollView>("article-body").scrollOffset = Vector2.zero;
        root.Q<Button>("PreviousSlideButton").SetEnabled(selected > 0);
        root.Q<Button>("NextSlideButton").SetEnabled(selected + 1 < articles.Length);
        for (int i = 0; i < terms.Length; i++) terms[i].EnableInClassList("selected", i == selected);
    }

    private void OnDestroy() => document?.Dispose();
}
