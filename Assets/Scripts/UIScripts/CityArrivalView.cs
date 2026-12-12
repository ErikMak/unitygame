using System;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class CityArrivalView : IDisposable
{
    private readonly HanseaticDocument document;
    private readonly JourneyController journey;
    private Action visit;
    public CityArrivalView(Transform parent, JourneyController controller)
    {
        journey=controller;
        document=new HanseaticDocument(parent,"CityArrival",60);
        HanseaticDocument.Art(document.Root.Q("result-panel"),"Events/ResultSurface");
        document.Root.Q<Button>("visit").clicked+=()=>{Close();visit?.Invoke();};
        document.Root.Q<Button>("dismiss").clicked+=Close;
        foreach(string name in new[]{"visit","dismiss"})
        {
            var button=document.Root.Q<Button>(name);
            button.AddToClassList("outlined-action");
            button.Add(new VisualElement { name=name+"-left", pickingMode=PickingMode.Ignore });
            button.Add(new VisualElement { name=name+"-right", pickingMode=PickingMode.Ignore });
            HanseaticDocument.DecorateAction(button);
        }
        Close();
    }
    public void Open(string city,Action enter)
    {
        visit=enter;
        document.Root.Q<Label>("result-text").text="Путь выводит Вас в город. Можно свернуть к стенам и решить здешние дела или сразу продолжить путь по маршруту.";
        document.Root.style.display=DisplayStyle.Flex;
        journey.IsPaused=true;
    }
    private void Close(){document.Root.style.display=DisplayStyle.None;journey.IsPaused=false;}
    public void Dispose(){Close();document.Dispose();}
}
