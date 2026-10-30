using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Explicit map-file actions backed by the existing atomic map serializer.</summary>
    internal sealed class MapFilePanel
    {
        private readonly TextField name,directory;
        private readonly DropdownField existing;
        private readonly Label status;
        private readonly VisualElement confirmation;
        private readonly RoadEditorApplication application;
        private readonly RoadEditingTool tool;
        private Network.MapDocument saved;
        private string savedPath;
        private Action pending;
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&(name.Contains(focus)||directory.Contains(focus)||existing.Contains(focus));
        public MapFilePanel(Foldout root,RoadEditorApplication application,RoadEditingTool tool)
        {
            this.application=application;this.tool=tool;
            name=new TextField("Nazwa"){name="mapFileName",value="Moja mapa",tooltip="Nazwa bez rozszerzenia; plik otrzyma końcówkę .trafficsim.json."};name.AddToClassList("number");root.Add(name);
            var row=new VisualElement();row.AddToClassList("row");root.Add(row);
            row.Add(new Button(New){name="newMap",text="Nowa",focusable=false});
            row.Add(new Button(Save){name="saveMap",text="Zapisz",focusable=false,tooltip="Zapisuje układ dróg, ronda, wyspy i reguły do pliku mapy, niezależnie od sceny Unity."});
            row.Add(new Button(Refresh){name="refreshMapFiles",text="Odśwież listę",focusable=false});
            existing=new DropdownField("Zapisane mapy"){name="savedMaps"};existing.AddToClassList("number");root.Add(existing);
            root.Add(new Button(Open){name="openMap",text="Otwórz wybraną mapę",focusable=false});
            var folder=new VisualElement();folder.AddToClassList("hidden");root.Add(new Button(()=>folder.ToggleInClassList("hidden")){name="toggleMapFolder",text="Folder zapisu",focusable=false});root.Add(folder);
            directory=new TextField{ name="mapFolder",value=Path.Combine(Application.persistentDataPath,"Maps"),isDelayed=true,tooltip="Folder plików .trafficsim.json. Możesz wskazać własną lokalizację."};folder.Add(directory);directory.RegisterValueChangedCallback(_=>Refresh());
            status=new Label{name="mapFileStatus"};status.AddToClassList("message");root.Add(status);
            confirmation=new VisualElement{name="mapFileConfirmation"};confirmation.AddToClassList("hidden");root.Add(confirmation);
            confirmation.Add(new Label("Potwierdź zastąpienie pliku lub niezapisanej mapy."));
            confirmation.Add(new Button(()=>{var action=pending;pending=null;confirmation.AddToClassList("hidden");action?.Invoke();}){name="confirmMapFile",text="Potwierdzam",focusable=false});
            confirmation.Add(new Button(()=>{pending=null;confirmation.AddToClassList("hidden");status.text="Anulowano.";}){name="cancelMapFile",text="Anuluj",focusable=false});
            Refresh();
        }
        public void RefreshFiles()=>Refresh();
        private void New()=>Guard(()=>
        {
            void Clear(){tool.SetMode(RoadToolMode.Select);application.NewMap();saved=application.Document;savedPath=null;name.SetValueWithoutNotify("Nowa mapa");status.text="Utworzono nową mapę.";}
            if(!ReferenceEquals(saved,application.Document)&&(application.Document.Entities.Count>0||application.Document.Revision>0)){pending=Clear;confirmation.RemoveFromClassList("hidden");status.text="Nowa mapa zastąpi niezapisane zmiany. Kontynuować?";}else Clear();
        });
        private void Guard(Action action)
        {try{action();}catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException||e is NotSupportedException||e is InvalidOperationException){status.text=e.Message;}}
        private void Refresh()=>Guard(()=>
        {
            var files=Directory.Exists(directory.value)?Directory.GetFiles(directory.value,"*.trafficsim.json").Select(Path.GetFileName).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList():new System.Collections.Generic.List<string>();
            string current=existing.value;existing.choices=files;existing.SetValueWithoutNotify(files.Contains(current)?current:files.FirstOrDefault()??"");
        });
        private void Save()=>Guard(()=>
        {
            var title=name.value.Trim();if(title.Length==0||title.IndexOfAny(Path.GetInvalidFileNameChars())>=0||title=="."||title=="..")throw new ArgumentException("Podaj poprawną nazwę mapy, bez ścieżki.");
            string folder=Path.GetFullPath(directory.value),path=Path.Combine(folder,title+".trafficsim.json");
            void Write()=>Guard(()=>{Directory.CreateDirectory(folder);application.SaveMap(path);saved=application.Document;savedPath=path;Refresh();existing.SetValueWithoutNotify(Path.GetFileName(path));status.text="Zapisano mapę: "+path;});
            if(File.Exists(path)&&!string.Equals(savedPath,path,StringComparison.OrdinalIgnoreCase)){pending=Write;confirmation.RemoveFromClassList("hidden");status.text="Plik już istnieje. Zastąpić go?";}else Write();
        });
        private void Open()=>Guard(()=>
        {
            if(string.IsNullOrEmpty(existing.value))throw new ArgumentException("Brak zapisanych map w wybranym folderze.");
            string folder=Path.GetFullPath(directory.value),path=Path.Combine(folder,Path.GetFileName(existing.value));
            void Read()=>Guard(()=>{tool.Cancel();application.OpenMap(path);tool.SetMode(RoadToolMode.Select);saved=application.Document;savedPath=path;name.SetValueWithoutNotify(Path.GetFileName(path).Replace(".trafficsim.json",""));status.text="Otwarto mapę: "+path;});
            if(!ReferenceEquals(saved,application.Document)&&(application.Document.Entities.Count>0||application.Document.Revision>0)){pending=Read;confirmation.RemoveFromClassList("hidden");status.text="Otworzenie zastąpi niezapisaną mapę. Zapisz ją najpierw lub potwierdź otwarcie."; }else Read();
        });
    }
}
