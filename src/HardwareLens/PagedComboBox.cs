using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HardwareLens;
public sealed class PagedComboBox : ComboBox
{
    private readonly Popup popup=new(){AllowsTransparency=true,StaysOpen=false,Placement=PlacementMode.Bottom};
    private int page;
    public const int ItemsPerPage=8;
    public bool IsPickerOpen=>popup.IsOpen;
    public int PageCount=>Math.Max(1,(Items.Count+ItemsPerPage-1)/ItemsPerPage);
    public IEnumerable<int> VisibleIndices=>Enumerable.Range(page*ItemsPerPage,Math.Min(ItemsPerPage,Math.Max(0,Items.Count-page*ItemsPerPage)));
    public void SetPage(int value){page=Math.Clamp(value,0,PageCount-1);if(popup.IsOpen){BuildPopup();FocusFirstItem();}}
    public PagedComboBox(){Style=(Style)Application.Current.FindResource(typeof(ComboBox));Unloaded+=(_,_)=>popup.IsOpen=false;popup.Opened+=(_,_)=>FocusFirstItem();MaxWidth=900;HorizontalAlignment=HorizontalAlignment.Left;}
    // Keyboard.Focus silently fails on a button whose popup content has not loaded yet, which left F4 and paging
    // without a focused item on busy machines; wait for the item to load, then focus it at input priority.
    private void FocusFirstItem()
    {
        if(popup.Child is not Border {Child:StackPanel stack} || stack.Children.OfType<Button>().FirstOrDefault() is not { } first)return;
        void FocusWhenReady()=>Dispatcher.BeginInvoke(()=>{if(popup.IsOpen && first.IsLoaded)Keyboard.Focus(first);},System.Windows.Threading.DispatcherPriority.Input);
        if(first.IsLoaded){FocusWhenReady();return;}
        RoutedEventHandler? loaded=null;loaded=(_,_)=>{first.Loaded-=loaded;FocusWhenReady();};first.Loaded+=loaded;
    }
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e){if(!popup.IsOpen){ShowPicker();e.Handled=true;return;}base.OnPreviewMouseLeftButtonDown(e);}
    protected override void OnPreviewKeyDown(KeyEventArgs e){if(e.Key is Key.Space or Key.F4 || e.Key==Key.Down && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)){ShowPicker();e.Handled=true;return;}base.OnPreviewKeyDown(e);}
    protected override void OnDropDownOpened(System.EventArgs e){IsDropDownOpen=false;ShowPicker();}
    private void ShowPicker(){page=Math.Max(0,SelectedIndex)/ItemsPerPage;BuildPopup();popup.PlacementTarget=this;popup.IsOpen=true;}
    private void BuildPopup()
    {
        var stack=new StackPanel();KeyboardNavigation.SetTabNavigation(stack,KeyboardNavigationMode.Cycle);
        stack.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;Focus();e.Handled=true;}else if(e.Key is Key.Enter or Key.Space && Keyboard.FocusedElement is Button focused){focused.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}else if(e.Key==Key.PageDown){SetPage(page+1);e.Handled=true;}else if(e.Key==Key.PageUp){SetPage(page-1);e.Handled=true;}};
        foreach(int index in VisibleIndices){int selected=index;string text=Items[index]?.ToString() ?? "";var label=new TextBlock {Text=$"{index+1}. {text}",ToolTip=text,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};var button=new Button {Content=label,HorizontalContentAlignment=HorizontalAlignment.Left,Height=30,Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,1,0,1)};button.Click+=(_,_)=>{SelectedIndex=selected;popup.IsOpen=false;Focus();};stack.Children.Add(button);}var controls=new DockPanel {Margin=new Thickness(0,4,0,0)};var prev=new Button {Content="Previous",IsEnabled=page>0,Padding=new Thickness(8,4,8,4)};prev.Click+=(_,_)=>SetPage(page-1);controls.Children.Add(prev);var next=new Button {Content="Next",IsEnabled=page+1<PageCount,Padding=new Thickness(8,4,8,4)};next.Click+=(_,_)=>SetPage(page+1);controls.Children.Add(next);controls.Children.Add(new TextBlock {Text=$"  {page+1}/{PageCount} · {Items.Count} items",VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White});stack.Children.Add(controls);popup.Child=new Border {Width=Math.Clamp(Math.Max(ActualWidth,360),360,800),Background=new SolidColorBrush(Color.FromRgb(8,8,10)),BorderBrush=Brushes.DimGray,BorderThickness=new Thickness(1),Padding=new Thickness(6),Child=stack};
    }
}
