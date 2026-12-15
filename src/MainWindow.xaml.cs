using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace TileGarden;
public partial class MainWindow:Window
{
    Profile profile=new();Game game=new();Board board=new([]);int? selected;Move? hint;bool paused,busy,closing,ready;readonly Stopwatch clock=Stopwatch.StartNew();double lastTick,lastSave;readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(250)};readonly CancellationTokenSource shutdown=new();
    public MainWindow()
    {
        InitializeComponent();MinHeight=Math.Min(MinHeight,SystemParameters.WorkArea.Height);MinWidth=Math.Min(MinWidth,SystemParameters.WorkArea.Width);Height=Math.Min(Height,SystemParameters.WorkArea.Height);Width=Math.Min(Width,SystemParameters.WorkArea.Width);InputMethod.SetIsInputMethodEnabled(this,false);
        Loaded+=(_,_)=>{try{profile=Store.Load();ActivateLayout(profile.ActiveLayout);ready=true;lastTick=clock.Elapsed.TotalSeconds;timer.Start();if(Store.Warning.Length>0)MessageText.Text=Store.Warning;}catch(Exception ex){Ui.Confirm(this,"无法读取游戏库",ex.Message,false);Close();}};
        timer.Tick+=(_,_)=>Tick();Closing+=(_,_)=>{closing=true;shutdown.Cancel();Tick();if(ready)Save();timer.Stop();};
    }
    static Brush Brush(string value)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
    void ActivateLayout(int layout)
    {
        if(!profile.Games.TryGetValue(layout,out var existing)){existing=Engine.Create(layout,RandomNumberGenerator.GetInt32(int.MaxValue));profile.Games[layout]=existing;}
        game=existing;profile.ActiveLayout=layout;board=new(game.Tiles);selected=null;hint=null;paused=false;MessageText.Text=game.Remaining==0?"本局已清盘，可重玩或开启新局。":game.History.Count>0?"已恢复本局进度，可继续配对或使用安全提示。":"选一张开放牌开始。每个开局都已验证可清盘。";Render();Save();
    }
    void Save(){try{Store.Save(profile);SaveText.Text="已在本机保存 · 三种布局分别续玩";}catch(Exception ex){SaveText.Text="自动保存失败，进度暂在内存："+ex.Message;}}
    static string Time(double seconds){var t=TimeSpan.FromSeconds(seconds);return t.TotalHours>=1?$"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}":$"{t.Minutes:00}:{t.Seconds:00}";}
    void Tick(){double now=clock.Elapsed.TotalSeconds,delta=now-lastTick;lastTick=now;if(ready&&IsActive&&game.Started&&!paused&&!busy&&game.Remaining>0)game.Seconds+=Math.Max(0,delta);TimeText.Text="用时  "+Time(game.Seconds);if(ready&&now-lastSave>5){lastSave=now;Save();}}
    void Render()
    {
        int? oldFocus=(Keyboard.FocusedElement as Button)?.Tag as int?;Button? focusTarget=null,firstFree=null;
        BoardCanvas.Children.Clear();int minY=game.Tiles.Min(t=>t.Y);BoardCanvas.Height=(game.Tiles.Max(t=>t.Y)-minY+1)*88+44;var mask=game.Mask;var pairs=board.Pairs(mask);RemainingText.Text=$"{game.Remaining} / {game.Tiles.Count}";PairsText.Text=$"当前可配  {pairs.Count} 对";TimeText.Text="用时  "+Time(game.Seconds);HintsText.Text=$"使用提示  {game.Hints} 次";BoardTitle.Text=Engine.LayoutNames[game.Layout];SeedText.Text="局号 "+game.Seed;
        RecordText.Text=profile.Records.TryGetValue(game.Layout,out var record)?$"已清盘 {record.Wins} 局\n最快 {Time(record.BestSeconds)}\n最少提示 {record.BestHints} 次":"清空牌局后记录成绩\n计时从第一次配对开始";
        foreach(Button button in LayoutButtons.Children)button.Background=(string)button.Tag==game.Layout.ToString()?Brushes.White:Brush("#f5f5f7");
        foreach(var tile in game.Tiles.OrderBy(t=>t.Z).ThenBy(t=>t.Y).ThenBy(t=>t.X)) {
            if(!board.Present(mask,tile.Id))continue;bool free=board.Free(mask,tile.Id),marked=selected==tile.Id||hint?.A==tile.Id||hint?.B==tile.Id;
            var button=new Button{Width=64,Height=80,Padding=new Thickness(0),Tag=tile.Id,IsEnabled=free&&!busy&&!paused,ToolTip=$"{Engine.FaceName(tile.Face)} · 第 {tile.Z+1} 层 · {(free?"开放":"被压住或两侧受阻")}",Background=free?Brushes.White:Brush("#e8e8ed"),BorderBrush=marked?Brush("#0071e3"):Brush("#d2d2d7"),BorderThickness=new Thickness(marked?3:1),Content=new TileFace{Face=tile.Face,Width=64,Height=80},Cursor=Cursors.Hand};
            var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetBinding(Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);content.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(content);template.VisualTree=border;
            var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(BorderBrushProperty,Brush("#0071e3")));focus.Setters.Add(new Setter(BorderThicknessProperty,new Thickness(3)));template.Triggers.Add(focus);button.Template=template;
            AutomationProperties.SetName(button,$"牌 {tile.Id+1}，{Engine.FaceName(tile.Face)}，第{tile.Z+1}层");button.Click+=TileClick;Canvas.SetLeft(button,28+tile.X*72+tile.Z*4);Canvas.SetTop(button,22+(tile.Y-minY)*88-tile.Z*4);BoardCanvas.Children.Add(button);if(button.IsEnabled){firstFree??=button;if(tile.Id==oldFocus)focusTarget=button;}
        }
        if(game.Remaining==0){var win=new StackPanel{Width=784};win.Children.Add(new TextBlock{Text="清盘完成",FontSize=30,FontWeight=FontWeights.SemiBold,Foreground=Brush("#0071e3"),HorizontalAlignment=HorizontalAlignment.Center});win.Children.Add(new TextBlock{Text=$"{Time(game.Seconds)} · 提示 {game.Hints} 次",FontSize=17,Margin=new Thickness(0,14,0,0),Foreground=Brush("#6e6e73"),HorizontalAlignment=HorizontalAlignment.Center});win.Children.Add(new TextBlock{Text="可以重玩这局，或开始一段新的挑战",FontSize=14,Margin=new Thickness(0,18,0,0),Foreground=Brush("#6e6e73"),HorizontalAlignment=HorizontalAlignment.Center});Canvas.SetTop(win,BoardCanvas.Height/2-60);BoardCanvas.Children.Add(win);}
        PauseCover.Visibility=paused?Visibility.Visible:Visibility.Collapsed;PauseButton.Content=paused?"继续":"暂停";UpdateButtons();if(oldFocus!=null)(focusTarget??firstFree)?.Focus();
    }
    void UpdateButtons(){UndoButton.IsEnabled=!busy&&!paused&&game.History.Count>0;RedoButton.IsEnabled=!busy&&!paused&&game.Redo.Count>0;HintButton.IsEnabled=!busy&&!paused&&game.Remaining>0;RestartButton.IsEnabled=!busy;NewButton.IsEnabled=!busy;PauseButton.IsEnabled=!busy&&game.Remaining>0;LayoutButtons.IsEnabled=!busy;}
    void TileClick(object sender,RoutedEventArgs e)
    {
        if(busy||paused)return;int id=(int)((Button)sender).Tag;hint=null;if(selected==id){selected=null;Render();return;}if(selected==null){selected=id;MessageText.Text="已选择 "+Engine.FaceName(game.Tiles[id].Face)+"，再选一张相同的开放牌。";Render();return;}
        var pair=new Move(selected.Value,id);if(!Engine.Play(game,pair)){selected=id;MessageText.Text="两张牌面不同，已改选 "+Engine.FaceName(game.Tiles[id].Face)+"。";Render();return;}selected=null;FinishMove("配对成功。");
    }
    void FinishMove(string message){if(game.Remaining==0){Store.RecordWin(profile,game);message=$"清盘完成！用时 {Time(game.Seconds)}，提示 {game.Hints} 次。可重玩或开启新局。";}else if(board.Pairs(game.Mask).Count==0)message="当前没有可配对，仍可撤销前面的选择，或重玩本局。";MessageText.Text=message;Render();Save();}
    void UndoClick(object sender,RoutedEventArgs e){if(busy||paused||!Engine.Undo(game))return;selected=null;hint=null;FinishMove("已撤销，可继续尝试另一条路线。");}
    void RedoClick(object sender,RoutedEventArgs e){if(busy||paused||!Engine.Redo(game))return;selected=null;hint=null;FinishMove("已重做。");}
    void LayoutClick(object sender,RoutedEventArgs e){if(busy)return;Tick();Save();ActivateLayout(int.Parse((string)((Button)sender).Tag));MessageText.Text="已恢复此布局的牌局。";}
    void NewClick(object sender,RoutedEventArgs e){if(busy)return;if(game.History.Count>0&&game.Remaining>0&&!Ui.Confirm(this,"新开一局","新局将替换当前布局的进度，其他布局保留。继续吗？"))return;profile.Games[game.Layout]=Engine.Create(game.Layout,RandomNumberGenerator.GetInt32(int.MaxValue));ActivateLayout(game.Layout);MessageText.Text="新开局已验证可清盘；不同选择仍可能进入死局。";}
    void RestartClick(object sender,RoutedEventArgs e){if(busy)return;if(game.History.Count>0&&game.Remaining>0&&!Ui.Confirm(this,"重玩本局","重玩相同牌局，计时和提示次数归零。继续吗？"))return;game.History.Clear();game.Redo.Clear();game.Seconds=0;game.Hints=0;game.Started=false;selected=null;hint=null;paused=false;MessageText.Text="已恢复本局开局。重复清盘同一局不会重复累计成绩。";Render();Save();}
    void PauseClick(object sender,RoutedEventArgs e){if(busy)return;Tick();paused=!paused;Render();Save();}
    async void HintClick(object sender,RoutedEventArgs e)
    {
        if(busy||paused||game.Remaining==0)return;Tick();busy=true;selected=null;hint=null;MessageText.Text="正在查找可清盘路线…";Render();var mask=game.Mask;
        try{var result=await Task.Run(()=>Engine.Solve(board,mask,game.Solution,cancellation:shutdown.Token));if(closing)return;
            if(result.Status=="solved"&&result.Path.Count>0){hint=result.Path[0];game.Hints++;MessageText.Text=$"蓝框标出一对 {Engine.FaceName(game.Tiles[hint.A].Face)}；已找到余下 {result.Path.Count} 对的完整清盘路线。";Save();}
            else MessageText.Text=result.Status=="impossible"?"已确认当前余局无法清盘。可以撤销最近选择再试；不会锁住撤销。":"搜索暂未完成，不能据此判定无解。可继续选择、撤销，或重玩。";
        }catch(OperationCanceledException){}catch(Exception ex){MessageText.Text="提示未完成："+ex.Message;}finally{busy=false;if(!closing)Render();}
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Ui.Confirm(this,"叠翠麻将玩法","这是单人麻将接龙。\n\n同面两张均开放时可以配对：上方无牌，左侧或右侧至少一侧无牌。浅灰牌尚被阻挡。\n\n每个开局都有验证过的清盘路线，但任意选择不保证能清盘。安全提示会搜索余局：找到解才标蓝框；无解和搜索超时分别说明。死局仍可撤销。\n\n三种布局分别保存。新开一局只替换当前布局；重玩保留原牌序。计时从首次配对开始，仅前台未暂停时运行。使用 Tab / Enter 也可选牌。",false);
    void WindowKeyDown(object sender,KeyEventArgs e)
    {
        Key key=e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key==Key.System?e.SystemKey:e.Key;
        if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.Z){UndoClick(this,e);e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.Y){RedoClick(this,e);e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.None&&key==Key.H){HintClick(this,e);e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.None&&key==Key.P){PauseClick(this,e);e.Handled=true;}else if(key==Key.Escape){selected=null;hint=null;Render();e.Handled=true;}
    }
}
