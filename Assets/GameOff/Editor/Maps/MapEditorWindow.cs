using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Editor.Maps
{
    public sealed class MapEditorWindow : EditorWindow
    {
        private enum Tool { Paint, Erase, Rectangle, Facility, Select }
        [SerializeField] private MapLayout layout;
        [SerializeField] private MapPalette palette;
        [SerializeField] private TileBase brush;
        [SerializeField] private GameObject prefab;
        private Sprite sourceSprite;
        private MapLayer layer;
        private MapLayer newTileLayer = MapLayer.Decoration;
        private Tool tool;
        private MapEraseTarget eraseTarget = MapEraseTarget.FacilityFirst;
        private bool erasingStroke, suppressPlacementPreview;
        private Vector2 lastErasePoint;
        private readonly HashSet<Vector2Int> erasedCells = new HashSet<Vector2Int>();
        private string lastAction = "";
        private Vector2 facilityScale = Vector2.one;
        private Material spritePreview;
        private readonly Dictionary<string,RenderTexture> previewTextures = new Dictionary<string,RenderTexture>();
        private int rotation;
        private bool flipX, flipY, solid, alternateMirror;
        private string paletteFilter = "";
        private Vector2 pan = new Vector2(16,16), sidebarScroll;
        private float zoom = 1f;
        private Vector2Int hover, rectangleStart;
        private bool dragging, rectangleActive;
        private Vector2Int lastPainted;
        private int undoGroup;
        private string selectedId;
        private readonly Dictionary<string,MapCell> lookup = new Dictionary<string,MapCell>();

        [MenuItem("GameOff/Map Editor")]
        public static void Open() { var window=GetWindow<MapEditorWindow>("地图编辑器"); window.minSize=new Vector2(980,640); }
        public static void OpenFor(MapLayout map, MapPalette colors)
        {var window=GetWindow<MapEditorWindow>("地图编辑器");window.minSize=new Vector2(980,640);window.layout=map;window.palette=colors;}
        private void OnEnable() { wantsMouseMove=true; Undo.undoRedoPerformed += Repaint; }
        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
            ClearPreviewTextures();
            if(spritePreview!=null)DestroyImmediate(spritePreview);
        }
        private void OnProjectChange(){ClearPreviewTextures();Repaint();}
        private void ClearPreviewTextures()
        {foreach(var texture in previewTextures.Values){texture.Release();DestroyImmediate(texture);}previewTextures.Clear();}
        private Texture PreviewTexture(Texture2D source,float cutoff)
        {
            if(spritePreview==null)
            {
                var shader=Shader.Find("Hidden/GameOff/Map Sprite Preview");
                if(shader!=null)spritePreview=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            if(cutoff<=0||spritePreview==null)return source;
            string key=source.GetInstanceID()+":"+cutoff;
            if(previewTextures.TryGetValue(key,out var cached))return cached;
            var texture=new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32)
                {filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
            var previous=RenderTexture.active;
            try{spritePreview.SetFloat("_Cutoff",cutoff);spritePreview.SetColor("_Color",Color.white);Graphics.Blit(source,texture,spritePreview);}
            finally{RenderTexture.active=previous;}
            previewTextures.Add(key,texture);return texture;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var chosen=(MapLayout)EditorGUILayout.ObjectField(layout,typeof(MapLayout),false,GUILayout.Width(260));
                if(chosen!=layout){layout=chosen;selectedId=null;pan=new Vector2(16,16);}
                if(GUILayout.Button("新建地图",EditorStyles.toolbarButton)) NewAsset<MapLayout>("NewRoom");
                if(GUILayout.Button("新建调色板",EditorStyles.toolbarButton)) NewAsset<MapPalette>("MapPalette");
                if(GUILayout.Button("复位视图",EditorStyles.toolbarButton)){pan=new Vector2(16,16);zoom=1;}
                if(GUILayout.Button("场景回写",EditorStyles.toolbarButton)) SceneLayoutSyncWindow.Open();
                if(GUILayout.Button("Scene 放置",EditorStyles.toolbarButton)) SceneFacilityPaletteWindow.Open();
                using(new EditorGUI.DisabledScope(layout==null))
                {
                    if(GUILayout.Button("保存布局",EditorStyles.toolbarButton)) Try(()=>{layout.ValidateData();AssetDatabase.SaveAssetIfDirty(layout);});
                    if(GUILayout.Button("导出 JSON",EditorStyles.toolbarButton)) Try(Export);
                    if(GUILayout.Button("导入 JSON",EditorStyles.toolbarButton)) Try(Import);
                    if(GUILayout.Button("生成/更新场景",EditorStyles.toolbarButton)) Try(BuildScene);
                }
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUILayout.VerticalScope(GUILayout.Width(290)))
                {
                    sidebarScroll=EditorGUILayout.BeginScrollView(sidebarScroll);
                    DrawSidebar();
                    EditorGUILayout.EndScrollView();
                }
                Rect canvas=GUILayoutUtility.GetRect(100,100,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
                DrawCanvas(canvas);
            }
            EditorGUILayout.LabelField(layout==null?"先新建或选择 Map Layout 资产":$"格子 {hover.x}, {hover.y}  |  {layout.tiles.Count} 个瓦片 / {layout.facilities.Count} 个设施  |  {lastAction}  |  Ctrl+Z撤销");
        }

        private void DrawSidebar()
        {
            EditorGUILayout.LabelField("布局数据",EditorStyles.boldLabel);
            if(layout!=null)
            {
                string room=EditorGUILayout.TextField("房间编号",layout.roomId);
                var size=EditorGUILayout.Vector2IntField("宽高（格）",layout.size);
                var cell=EditorGUILayout.Vector2Field("每格世界尺寸",layout.cellSize);
                size=new Vector2Int(Mathf.Clamp(size.x,1,256),Mathf.Clamp(size.y,1,256));
                cell=new Vector2(Mathf.Max(.01f,cell.x),Mathf.Max(.01f,cell.y));
                if(room!=layout.roomId||size!=layout.size||cell!=layout.cellSize)
                    Change(()=>{layout.roomId=room;layout.size=size;layout.cellSize=cell;},"Map settings");
                int outside=layout.tiles.Count(t=>!layout.Contains(t.position))+layout.facilities.Count(f=>!layout.Contains(f.cell));
                if(outside>0)
                {
                    EditorGUILayout.HelpBox($"缩小地图后有 {outside} 个越界条目。扩大尺寸恢复显示，或清除越界数据。",MessageType.Warning);
                    if(GUILayout.Button("清除越界条目"))Change(()=>{layout.tiles.RemoveAll(t=>!layout.Contains(t.position));layout.facilities.RemoveAll(f=>!layout.Contains(f.cell));},"Remove out-of-bounds entries");
                }
            }
            tool=(Tool)EditorGUILayout.EnumPopup("工具",tool);
            if(tool==Tool.Erase)
                eraseTarget=(MapEraseTarget)EditorGUILayout.Popup("擦除目标",(int)eraseTarget,new[]{"设施优先（保留其下地板）","仅当前瓦片层","仅设施"});
            using(new EditorGUI.DisabledScope(tool==Tool.Facility||tool==Tool.Select))
                layer=(MapLayer)EditorGUILayout.EnumPopup("瓦片绘制层",layer);
            brush=(TileBase)EditorGUILayout.ObjectField("当前 Tile",brush,typeof(TileBase),false);
            if(brush is RuinedWallTile wallBrush&&wallBrush.autoConnect)
                EditorGUILayout.HelpBox("自动墙按同层上下左右邻墙连接。边框请分四条边绘制，矩形工具会填满区域；自动墙忽略旋转与翻转。",MessageType.Info);
            if(brush is RuinedWallTile perspectiveWall&&perspectiveWall.fixedPerspective)
                EditorGUILayout.HelpBox("2.5D墙占地1格，立面向上延伸2格。方向由连接形状决定，固定视角墙不旋转或翻转。擦除请点击墙脚所在格。",MessageType.Info);
            prefab=(GameObject)EditorGUILayout.ObjectField("设施 Prefab",prefab,typeof(GameObject),false);
            if(prefab!=null&&!PrefabUtility.IsPartOfPrefabAsset(prefab))EditorGUILayout.HelpBox("设施请选择 Project 中保存的预制体。",MessageType.Warning);
            if(tool==Tool.Facility)
            {
                facilityScale=EditorGUILayout.Vector2Field("新设施缩放",facilityScale);
                facilityScale=new Vector2(Mathf.Max(.01f,facilityScale.x),Mathf.Max(.01f,facilityScale.y));
                EditorGUILayout.HelpBox("设施保存在独立对象列表，按精灵实际尺寸跨格显示；放置与删除均不改地板数据。",MessageType.Info);
            }
            rotation=EditorGUILayout.IntSlider("旋转（90°步进）",rotation,0,3);
            using(new EditorGUILayout.HorizontalScope()){flipX=GUILayout.Toggle(flipX,"水平翻转");flipY=GUILayout.Toggle(flipY,"垂直翻转");}
            alternateMirror=EditorGUILayout.Toggle("按格子奇偶镜像铺设",alternateMirror);
            EditorGUILayout.Space();
            palette=(MapPalette)EditorGUILayout.ObjectField("调色板",palette,typeof(MapPalette),false);
            if(palette!=null)
            {
                if(GUILayout.Button("将当前 Tile / Prefab 加入调色板"))
                {
                    Undo.RecordObject(palette,"Add palette item");
                    if(brush!=null&&!palette.tiles.Contains(brush))palette.tiles.Add(brush);
                    if(prefab!=null&&PrefabUtility.IsPartOfPrefabAsset(prefab)&&!palette.facilities.Contains(prefab))palette.facilities.Add(prefab);
                    EditorUtility.SetDirty(palette);AssetDatabase.SaveAssetIfDirty(palette);
                }
                paletteFilter=EditorGUILayout.TextField("筛选名称 / 设施编号",paletteFilter);
                foreach(var tile in palette.tiles.Where(t=>t!=null&&t.name.IndexOf(paletteFilter,StringComparison.OrdinalIgnoreCase)>=0))
                    if(GUILayout.Button(new GUIContent(tile.name,AssetPreview.GetMiniThumbnail(tile)),GUILayout.Height(30)))
                    {
                        brush=tile;tool=Tool.Paint;
                        layer=tile.name.StartsWith("Floor_",StringComparison.Ordinal)||tile.name.StartsWith("Cold25D_Floor_",StringComparison.Ordinal)||tile.name=="PlaceholderFloor"?MapLayer.Floor:
                            tile is Tile concrete&&concrete.colliderType!=Tile.ColliderType.None?MapLayer.Walls:MapLayer.Decoration;
                    }
                foreach(var item in palette.facilities.Where(p=>p!=null&&p.name.IndexOf(paletteFilter,StringComparison.OrdinalIgnoreCase)>=0))
                    if(GUILayout.Button(new GUIContent(item.name,AssetPreview.GetMiniThumbnail(item)),GUILayout.Height(30))){prefab=item;tool=Tool.Facility;}
            }
            EditorGUILayout.Space();EditorGUILayout.LabelField("从精灵创建 Tile 资产",EditorStyles.boldLabel);
            sourceSprite=(Sprite)EditorGUILayout.ObjectField("Sprite",sourceSprite,typeof(Sprite),false);
            newTileLayer=(MapLayer)EditorGUILayout.EnumPopup("新Tile目标层",newTileLayer);
            solid=EditorGUILayout.Toggle("实体碰撞 Tile",solid);
            if(sourceSprite!=null)EditorGUILayout.HelpBox("设备请优先使用设施Prefab。把设备做成Floor层Tile会替换同格地板；叠加贴花请选择Decoration。",MessageType.Info);
            using(new EditorGUI.DisabledScope(sourceSprite==null))
                if(GUILayout.Button("创建 Tile 并选为画笔"))Try(CreateTile);
            DrawSelection();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Erase默认先删命中设施，空处擦当前瓦片层；可选仅设施/仅瓦片。Paint/Rectangle右键同样设施优先，Facility/Select右键只删设施。重叠时每次单击删最后放置的一件，可看底部数量确认。",MessageType.Info);
        }

        private void DrawSelection()
        {
            if(layout==null)return;
            var item=layout.facilities.Find(f=>f.id==selectedId);
            if(item==null)return;
            EditorGUILayout.Space();EditorGUILayout.LabelField("选中设施："+(item.prefab!=null?item.prefab.name:"缺失预制体"),EditorStyles.boldLabel);
            Rect bounds=MapFacilityGeometry.BoundsOf(item,layout.cellSize);
            EditorGUILayout.LabelField($"显示范围：{bounds.width/layout.cellSize.x:0.##} × {bounds.height/layout.cellSize.y:0.##} 格");
            var cell=EditorGUILayout.Vector2IntField("所在格",item.cell);
            var offset=EditorGUILayout.Vector2Field("格内偏移",item.offset);
            float angle=EditorGUILayout.FloatField("旋转角度",item.rotation);
            var scale=EditorGUILayout.Vector2Field("缩放",item.scale);
            scale=new Vector2(Mathf.Max(.01f,scale.x),Mathf.Max(.01f,scale.y));
            if(layout.Contains(cell)&&(cell!=item.cell||offset!=item.offset||angle!=item.rotation||scale!=item.scale))
                Change(()=>{item.cell=cell;item.offset=offset;item.rotation=angle;item.scale=scale;},"Edit facility");
            if(GUILayout.Button("删除选中设施"))Change(()=>{layout.facilities.Remove(item);selectedId=null;},"Delete facility");
        }

        private void DrawCanvas(Rect canvas)
        {
            EditorGUI.DrawRect(canvas,new Color(.09f,.12f,.15f));
            if(layout==null){GUI.Label(canvas,"在上方新建地图资产，然后选择 Tile 或设施预制体。");return;}
            lookup.Clear();foreach(var cell in layout.tiles)lookup[cell.layer+":"+cell.position]=cell;
            Vector2 mouse=Event.current.mousePosition-canvas.position;
            float step=32*zoom;
            hover=new Vector2Int(Mathf.FloorToInt((mouse.x-pan.x)/step),layout.size.y-1-Mathf.FloorToInt((mouse.y-pan.y)/step));
            GUI.BeginClip(canvas);
            int left=Mathf.Max(0,Mathf.FloorToInt(-pan.x/step));int right=Mathf.Min(layout.size.x,Mathf.CeilToInt((canvas.width-pan.x)/step));
            int top=Mathf.Max(0,Mathf.FloorToInt(-pan.y/step));int bottom=Mathf.Min(layout.size.y,Mathf.CeilToInt((canvas.height-pan.y)/step)+2);
            for(int row=top;row<bottom;row++)for(int x=left;x<right;x++)
            {
                int y=layout.size.y-1-row;Rect rect=new Rect(pan.x+x*step,pan.y+row*step,step,step);
                EditorGUI.DrawRect(rect,((x+y)&1)==0?new Color(.17f,.20f,.23f):new Color(.19f,.22f,.25f));
                foreach(MapLayer mapLayer in Enum.GetValues(typeof(MapLayer)))
                    if(lookup.TryGetValue(mapLayer+":"+new Vector2Int(x,y),out var value))
                        DrawTile(rect,value);
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,rect.width,1),new Color(0,0,0,.25f));
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,1,rect.height),new Color(0,0,0,.25f));
            }
            foreach(var facility in layout.facilities)DrawFacility(facility,step,facility.id==selectedId);
            if(layout.Contains(hover))
            {
                Rect outline=CellRect(hover,step);
                if(dragging&&rectangleActive)
                {var a=CellRect(rectangleStart,step);outline=Rect.MinMaxRect(Mathf.Min(a.x,outline.x),Mathf.Min(a.y,outline.y),Mathf.Max(a.xMax,outline.xMax),Mathf.Max(a.yMax,outline.yMax));}
                if(tool==Tool.Facility&&prefab!=null&&!erasingStroke&&!suppressPlacementPreview)
                {
                    var ghost=new MapFacility {prefab=prefab,cell=hover,rotation=rotation*90f,scale=facilityScale};
                    DrawFacility(ghost,step,true,.5f);
                    GUI.Label(CellRect(hover,step),"放置预览",EditorStyles.miniLabel);
                }
                else if(tool==Tool.Select)DrawOutline(outline,new Color(.3f,1f,.8f,.6f));
                else EditorGUI.DrawRect(outline,new Color(.3f,1f,.8f,.18f));
            }
            GUI.EndClip();
            HandleInput(canvas,mouse,step,Event.current);
        }

        private Rect CellRect(Vector2Int cell,float step){return new Rect(pan.x+cell.x*step,pan.y+(layout.size.y-1-cell.y)*step,step,step);}
        private Vector2 MapPoint(Vector2 canvasPoint,float step)
        {return new Vector2((canvasPoint.x-pan.x)/step*layout.cellSize.x,(layout.size.y-(canvasPoint.y-pan.y)/step)*layout.cellSize.y);}
        private MapFacility PickFacility(Vector2 canvasPoint,float step)
        {return MapEditorOperations.PickFacility(layout,MapPoint(canvasPoint,step));}
        private void DrawFacility(MapFacility item,float step,bool selected,float opacity=1f)
        {
            var parts=MapFacilityGeometry.GetParts(item,layout.cellSize);
            var worldToCanvas=Matrix4x4.TRS(new Vector3(pan.x,pan.y+layout.size.y*step,0),Quaternion.identity,
                new Vector3(step/layout.cellSize.x,-step/layout.cellSize.y,1));
            if(Event.current.type==EventType.Repaint)
            {
                if(spritePreview==null)
                {
                    var shader=Shader.Find("Hidden/GameOff/Map Sprite Preview");
                    if(shader!=null)spritePreview=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                }
                foreach(var part in parts)
                {
                    var previous=GUI.matrix;
                    try
                    {
                        var bounds=part.sprite.bounds;
                        var localToCanvas=worldToCanvas*part.localToMap;
                        Vector2 origin=localToCanvas.MultiplyPoint3x4(new Vector3(bounds.min.x,bounds.max.y,0));
                        Vector2 right=(Vector2)localToCanvas.MultiplyPoint3x4(new Vector3(bounds.max.x,bounds.max.y,0))-origin;
                        Vector2 down=(Vector2)localToCanvas.MultiplyPoint3x4(new Vector3(bounds.min.x,bounds.min.y,0))-origin;
                        float width=right.magnitude,height=down.magnitude;
                        if(width<.01f||height<.01f)continue;
                        // Keep real canvas pixel bounds so IMGUI clipping does not discard a transformed unit rect.
                        // The matrix only rotates/shears around the visible rectangle's own origin.
                        var basis=Matrix4x4.identity;
                        basis.SetColumn(0,new Vector4(right.x/width,right.y/width,0,0));
                        basis.SetColumn(1,new Vector4(down.x/height,down.y/height,0,0));
                        GUI.matrix=previous*Matrix4x4.Translate(origin)*basis*Matrix4x4.Translate(-origin);
                        var drawRect=new Rect(origin.x,origin.y,width,height);
                        Rect tr=part.sprite.textureRect;
                        var uv=new Rect(tr.x/part.sprite.texture.width,tr.y/part.sprite.texture.height,
                            tr.width/part.sprite.texture.width,tr.height/part.sprite.texture.height);
                        Color color=part.color;color.a*=opacity;
                        float cutoff=part.material!=null&&part.material.HasProperty("_Cutoff")?part.material.GetFloat("_Cutoff"):0f;
                        var oldColor=GUI.color;
                        try{GUI.color=color;GUI.DrawTextureWithTexCoords(drawRect,PreviewTexture(part.sprite.texture,cutoff),uv,true);}
                        finally{GUI.color=oldColor;}
                    }
                    finally{GUI.matrix=previous;}
                }
            }
            Rect area=MapFacilityGeometry.BoundsOf(item,layout.cellSize);
            var topLeft=worldToCanvas.MultiplyPoint3x4(new Vector3(area.xMin,area.yMax,0));
            var bottomRight=worldToCanvas.MultiplyPoint3x4(new Vector3(area.xMax,area.yMin,0));
            var rect=Rect.MinMaxRect(topLeft.x,topLeft.y,bottomRight.x,bottomRight.y);
            if(selected)DrawOutline(rect,new Color(.3f,1f,.8f,opacity));
            if(parts.Count==0)GUI.Label(rect,item.prefab!=null?item.prefab.name:"缺失设施");
        }
        private static void DrawOutline(Rect rect,Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x,rect.y,rect.width,1),color);EditorGUI.DrawRect(new Rect(rect.x,rect.yMax-1,rect.width,1),color);
            EditorGUI.DrawRect(new Rect(rect.x,rect.y,1,rect.height),color);EditorGUI.DrawRect(new Rect(rect.xMax-1,rect.y,1,rect.height),color);
        }
        private void DrawTile(Rect rect,MapCell cell)
        {
            Sprite sprite=(cell.tile as Tile)?.sprite;
            var wall=cell.tile as RuinedWallTile;
            bool automatic=wall!=null&&wall.autoConnect;
            if(automatic)
            {
                int mask=wall.Mask(Neighbor(cell,Vector2Int.up),Neighbor(cell,Vector2Int.right),
                    Neighbor(cell,Vector2Int.down),Neighbor(cell,Vector2Int.left));
                sprite=wall.SpriteForMaskAt(mask,cell.position.x);
            }
            if(sprite==null){GUI.DrawTexture(rect,AssetPreview.GetMiniThumbnail(cell.tile),ScaleMode.ScaleToFit);return;}
            var previous=GUI.matrix;
            var previousColor=GUI.color;
            if(cell.tile is Tile coloredTile)GUI.color*=coloredTile.color;
            bool fixedView=wall!=null&&wall.fixedPerspective;
            if(!automatic&&!fixedView)GUI.matrix=previous*Matrix4x4.Translate(rect.center)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-cell.rotation*90))
                *Matrix4x4.Scale(new Vector3(cell.flipX?-1:1,cell.flipY?-1:1,1))*Matrix4x4.Translate(-rect.center);
            if(wall!=null)rect=TileSpriteRect(rect,sprite,layout.cellSize);
            Rect tr=sprite.textureRect;var uv=new Rect(tr.x/sprite.texture.width,tr.y/sprite.texture.height,tr.width/sprite.texture.width,tr.height/sprite.texture.height);
            try
            {
                float cutoff=wall!=null&&wall.wallMaterial!=null?wall.wallMaterial.GetFloat("_Cutoff"):0f;
                GUI.DrawTextureWithTexCoords(rect,wall!=null?PreviewTexture(sprite.texture,cutoff):sprite.texture,uv,true);
            }
            finally{GUI.matrix=previous;GUI.color=previousColor;}
        }
        // Sprite bounds include the pivot. Tall facades must extend above their footprint,
        // while the layout still records and erases just one ground cell.
        internal static Rect TileSpriteRect(Rect cell,Sprite sprite,Vector2 cellSize)
        {
            Bounds bounds=sprite.bounds;
            return new Rect(cell.center.x+bounds.min.x*cell.width/cellSize.x,
                cell.center.y-bounds.max.y*cell.height/cellSize.y,
                bounds.size.x*cell.width/cellSize.x,bounds.size.y*cell.height/cellSize.y);
        }
        private TileBase Neighbor(MapCell cell,Vector2Int direction)
        {
            if(lookup.TryGetValue(cell.layer+":"+(cell.position+direction),out var neighbor))return neighbor.tile;
            if(cell.layer!=MapLayer.Walls)return null;
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            if(station==null)return null;
            var part=station.parts.FirstOrDefault(p=>p.layout==layout);if(part==null)return null;
            Vector2Int global=part.origin+cell.position+direction;
            foreach(var other in station.parts)
            {
                if(other==part)continue;
                var local=global-other.origin;
                if(!other.layout.Contains(local))continue;
                var wall=other.layout.tiles.FirstOrDefault(c=>c.layer==MapLayer.Walls&&c.position==local);
                if(wall!=null)return wall.tile;
            }
            return null;
        }

        private void HandleInput(Rect canvas,Vector2 mouse,float step,Event e)
        {
            if(e.rawType==EventType.MouseUp&&dragging)
            {
                if(rectangleActive&&canvas.Contains(e.mousePosition)&&layout.Contains(hover))
                    for(int x=Mathf.Min(rectangleStart.x,hover.x);x<=Mathf.Max(rectangleStart.x,hover.x);x++)
                        for(int y=Mathf.Min(rectangleStart.y,hover.y);y<=Mathf.Max(rectangleStart.y,hover.y);y++)Paint(new Vector2Int(x,y));
                dragging=false;rectangleActive=false;erasingStroke=false;erasedCells.Clear();Undo.CollapseUndoOperations(undoGroup);e.Use();Repaint();return;
            }
            if(!canvas.Contains(e.mousePosition))return;
            if(e.type==EventType.ScrollWheel)
            {
                float old=zoom;zoom=Mathf.Clamp(zoom*(e.delta.y>0?.9f:1.1f),.25f,3f);
                pan=mouse-(mouse-pan)*(zoom/old);e.Use();Repaint();return;
            }
            if(e.type==EventType.MouseDrag&&(e.button==2||(e.button==0&&e.alt)))
            {pan+=e.delta;e.Use();Repaint();return;}
            if(e.type==EventType.KeyDown&&!EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.R)rotation=(rotation+1)%4;
                else if(e.keyCode==KeyCode.X)flipX=!flipX;
                else if(e.keyCode==KeyCode.Y)flipY=!flipY;
                else return;
                e.Use();Repaint();return;
            }
            if(e.alt)return;
            if(e.type==EventType.MouseDown&&tool==Tool.Select&&e.button==0)
            {selectedId=PickFacility(mouse,step)?.id;e.Use();Repaint();return;}
            if(e.type==EventType.MouseDown&&(e.button==1||(tool==Tool.Erase&&e.button==0)))
            {
                Undo.IncrementCurrentGroup();undoGroup=Undo.GetCurrentGroup();
                Undo.RegisterCompleteObjectUndo(layout,"Erase map objects");
                dragging=true;rectangleActive=false;erasingStroke=true;suppressPlacementPreview=true;
                erasedCells.Clear();lastErasePoint=mouse;EraseAt(mouse,step);
                e.Use();Repaint();return;
            }
            if(e.type==EventType.MouseDrag&&dragging&&erasingStroke)
            {
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(lastErasePoint,mouse)/Mathf.Max(1,step*.25f)));
                for(int i=1;i<=steps;i++)EraseAt(Vector2.Lerp(lastErasePoint,mouse,(float)i/steps),step);
                lastErasePoint=mouse;e.Use();Repaint();return;
            }
            if(!layout.Contains(hover))return;
            if(e.type==EventType.MouseDown&&(e.button==0||e.button==1))
            {
                if(tool!=Tool.Facility&&brush==null&&tool!=Tool.Erase&&e.button==0)return;
                if(tool==Tool.Facility&&e.button==0&&(prefab==null||!PrefabUtility.IsPartOfPrefabAsset(prefab)))return;
                Undo.IncrementCurrentGroup();undoGroup=Undo.GetCurrentGroup();
                Undo.RegisterCompleteObjectUndo(layout,"Edit map layout");dragging=true;rectangleStart=hover;lastPainted=hover;
                rectangleActive=tool==Tool.Rectangle&&e.button==0;
                if(tool!=Tool.Rectangle)Paint(hover);
                e.Use();Repaint();
            }
            else if(e.type==EventType.MouseDrag&&dragging&&tool==Tool.Paint&&e.button==0)
            {
                int dx=hover.x-lastPainted.x,dy=hover.y-lastPainted.y;
                int steps=Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dy));
                for(int i=0;i<=steps;i++)
                    Paint(new Vector2Int(lastPainted.x+Mathf.RoundToInt(dx*(steps==0?0f:(float)i/steps)),
                        lastPainted.y+Mathf.RoundToInt(dy*(steps==0?0f:(float)i/steps))));
                lastPainted=hover;e.Use();Repaint();
            }
            else if(e.type==EventType.MouseMove){suppressPlacementPreview=false;Repaint();}
        }

        private void EraseAt(Vector2 canvasPoint,float step)
        {
            var point=MapPoint(canvasPoint,step);
            var cell=new Vector2Int(Mathf.FloorToInt(point.x/layout.cellSize.x),Mathf.FloorToInt(point.y/layout.cellSize.y));
            if(erasedCells.Contains(cell))return;
            var target=tool==Tool.Erase?eraseTarget:
                tool==Tool.Facility||tool==Tool.Select?MapEraseTarget.FacilitiesOnly:MapEraseTarget.FacilityFirst;
            var result=MapEditorOperations.Erase(layout,point,cell,layer,target);
            if(!result.changed)return;
            erasedCells.Add(cell);
            if(!string.IsNullOrEmpty(result.facilityId))
            {
                if(selectedId==result.facilityId)selectedId=null;
                lastAction=$"已删除设施，剩余{layout.facilities.Count}件";
            }
            else lastAction="已擦除"+layer+"层瓦片";
            EditorUtility.SetDirty(layout);
        }

        private void Paint(Vector2Int cell)
        {
            if(tool==Tool.Facility)
            {
                var item=layout.Place(prefab,cell,rotation*90f,facilityScale);selectedId=item?.id;
            }
            else
            {
                bool automatic=brush is RuinedWallTile wall&&(wall.autoConnect||wall.fixedPerspective);
                layout.Paint(cell,layer,brush,automatic?0:rotation,
                    !automatic&&(flipX^(alternateMirror&&(cell.x&1)!=0)),!automatic&&(flipY^(alternateMirror&&(cell.y&1)!=0)));
            }
            EditorUtility.SetDirty(layout);
        }

        private void Change(Action action,string label){Undo.RegisterCompleteObjectUndo(layout,label);action();EditorUtility.SetDirty(layout);Repaint();}
        private void Try(Action action){try{action();}catch(Exception ex){EditorUtility.DisplayDialog("地图编辑器",ex.Message,"确定");}}
        private void NewAsset<T>(string suggested) where T:ScriptableObject
        {
            string path=EditorUtility.SaveFilePanelInProject("保存新资产",suggested,"asset","选择 Project 内的存储位置");
            if(string.IsNullOrEmpty(path))return;
            var asset=CreateInstance<T>();AssetDatabase.CreateAsset(asset,path);AssetDatabase.SaveAssets();
            if(asset is MapLayout map)layout=map;if(asset is MapPalette colors)palette=colors;
        }
        private void CreateTile()
        {
            string path=EditorUtility.SaveFilePanelInProject("保存 Tile",sourceSprite.name+"_Tile","asset","创建可加入调色板的 Tile 资产");
            if(string.IsNullOrEmpty(path))return;
            var tile=CreateInstance<Tile>();tile.sprite=sourceSprite;tile.colliderType=solid?Tile.ColliderType.Grid:Tile.ColliderType.None;
            AssetDatabase.CreateAsset(tile,path);AssetDatabase.SaveAssets();brush=tile;tool=Tool.Paint;layer=newTileLayer;
        }
        private void Export(){string path=EditorUtility.SaveFilePanel("导出布局 JSON","",layout.roomId+".json","json");if(!string.IsNullOrEmpty(path))File.WriteAllText(path,MapLayoutJson.Export(layout));}
        private void Import(){string path=EditorUtility.OpenFilePanel("导入布局 JSON","","json");if(!string.IsNullOrEmpty(path)){MapLayoutJson.Import(File.ReadAllText(path),layout);selectedId=null;Repaint();}}

        private void BuildScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑模式下生成地图。");
            layout.ValidateData();
            var active=EditorSceneManager.GetActiveScene();
            var matches=FindObjectsOfType<MapLayoutRoot>().Where(r=>r.layout==layout&&r.gameObject.scene==active).ToArray();
            MapLayoutRoot old=null;
            var selected=Selection.activeGameObject!=null?Selection.activeGameObject.GetComponentInParent<MapLayoutRoot>():null;
            if(selected!=null&&selected.layout==layout&&selected.gameObject.scene==active)old=selected;
            else if(matches.Length==1)old=matches[0];
            else if(matches.Length>1)throw new InvalidOperationException("场景有多份此布局，请先选中要更新的地图根对象。");
            if(old!=null&&!EditorUtility.DisplayDialog("重新生成地图","此操作会重建选中地图的生成内容。场景内对该地图的手动修改不会回写布局，可用Ctrl+Z撤销。","重建","取消"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Build map layout");
            var result=MapLayoutFactory.Create(layout,old!=null?old.transform.parent:null,
                (asset,parent)=>(GameObject)PrefabUtility.InstantiatePrefab(asset,parent));
            foreach(var child in result.GetComponentsInChildren<Transform>(true))
                if(PrefabUtility.IsPartOfPrefabInstance(child))PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            Undo.RegisterCreatedObjectUndo(result,"Build map layout");
            if(old!=null)
            {
                result.transform.localPosition=old.transform.localPosition;result.transform.localRotation=old.transform.localRotation;result.transform.localScale=old.transform.localScale;
                Undo.DestroyObjectImmediate(old.gameObject);
            }
            Selection.activeGameObject=result;Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(active);
        }
    }
}
