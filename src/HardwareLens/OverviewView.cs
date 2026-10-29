using System.Windows;
using System.Windows.Controls;

namespace HardwareLens;

public partial class MainWindow
{
    private Border? overviewSummary;
    public bool OverviewFitsViewport => overviewSummary is not null && ContentScroll.ScrollableHeight < 1 &&
        overviewSummary.TranslatePoint(new Point(0,overviewSummary.ActualHeight),ContentScroll).Y <= ContentScroll.ActualHeight+1;

    private void SizeOverviewChart()
    {
        if(category=="Overview" && string.IsNullOrWhiteSpace(SearchBox.Text))
            chart.Height=Math.Clamp(ContentScroll.ActualHeight-318,46,120);
    }
    private void RenderOverview()
    {
        overviewTiles.Clear();
        var metrics=new Grid {Margin=new Thickness(0,6,0,2)};
        for(int i=0;i<3;i++)metrics.ColumnDefinitions.Add(new ColumnDefinition());
        (Border Card,TextBlock Value,StackPanel Footer) Metric(string label,int column)
        {
            var stack=new StackPanel();stack.Children.Add(Text(label,10,"#A0A7B9"));
            var value=Text("—",24);value.Margin=new Thickness(0,1,0,1);stack.Children.Add(value);
            var footer=new StackPanel {Orientation=Orientation.Horizontal};stack.Children.Add(footer);
            var card=Panel(stack,new Thickness(0,0,column==2 ? 0 : 8,0));card.Padding=new Thickness(10,8,10,8);card.Height=84;
            var tile=MetricTile(label,card);Grid.SetColumn(tile,column);metrics.Children.Add(tile);return(card,value,footer);
        }
        var cpu=Metric("CPU",0);cpuValue=cpu.Value;cpu.Footer.Children.Add(Text("Temp  ",10,"#969DAE"));
        temperatureValue=Text("—",12);temperatureHint=Text("Waiting for a reading",11);temperatureValue.ToolTip=temperatureHint;cpu.Footer.Children.Add(temperatureValue);cpu.Card.ToolTip=First("Processor");
        var gpu=Metric("GPU",1);gpuUsageValue=gpu.Value;gpu.Footer.Children.Add(Text("Temp  ",10,"#969DAE"));gpuTemperatureValue=Text("—",12);gpu.Footer.Children.Add(gpuTemperatureValue);
        gpuHint=Text("Waiting for a reading",11);gpu.Card.ToolTip=gpuHint;
        var gpuContent=gpu.Card.Child;gpu.Card.Child=null;
        var gpuLayer=new Grid();gpuLayer.Children.Add(gpuContent);
        gpuStatusBadge=Text("Live",11,"#FFABB6");
        var badge=new Border {Child=gpuStatusBadge,Background=Brush("#2D3543"),BorderBrush=Brush("#596377"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(4,0,4,0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,-14,0,0),Effect=SurfaceShadow()};
        gpuLayer.Children.Add(badge);gpu.Card.Child=gpuLayer;RefreshGpuBadge();
        var memory=Metric("Memory",2);memoryValue=memory.Value;memoryHint=Text("Waiting for a reading",10,"#969DAE");memory.Footer.Children.Add(memoryHint);
        Body.Children.Add(metrics);

        var inventory=new StackPanel();var heading=new DockPanel();
        var benchmark=new Button {Content="Benchmark  →",Padding=new Thickness(8,3,8,3),FontSize=10,HorizontalAlignment=HorizontalAlignment.Right};
        benchmark.Click+=(_,_)=>SelectCategory("Benchmark");DockPanel.SetDock(benchmark,Dock.Right);heading.Children.Add(benchmark);heading.Children.Add(Text("Hardware Summary",14));inventory.Children.Add(heading);
        foreach(string name in new[]{"Processor","Graphics","Memory","Motherboard","Storage","Operating system"})
        {
            var row=new Grid {Height=23};row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(104)});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(25)});
            var label=Text(UiLabels.Header(name),11,"#969DAE");label.TextWrapping=TextWrapping.NoWrap;row.Children.Add(label);
            string device=First(name);var value=Text(device,11);value.TextWrapping=TextWrapping.NoWrap;value.TextTrimming=TextTrimming.CharacterEllipsis;value.ToolTip=device;Grid.SetColumn(value,1);row.Children.Add(value);
            var details=new Button {Content="→",Padding=new Thickness(3,1,3,1),FontSize=11,Background=System.Windows.Media.Brushes.Transparent,BorderBrush=System.Windows.Media.Brushes.Transparent,ToolTip=$"View {name.ToLowerInvariant()} details"};
            System.Windows.Automation.AutomationProperties.SetName(details,$"View {name} details");details.Click+=(_,_)=>SelectCategory(name);Grid.SetColumn(details,2);row.Children.Add(details);inventory.Children.Add(row);
        }
        overviewSummary=Panel(inventory,new Thickness(0,0,0,8));overviewSummary.Padding=new Thickness(10,8,10,8);Body.Children.Add(overviewSummary);
        overviewSummary.Background=Brush("#202630");

        var activity=new StackPanel();var activityHeader=new DockPanel();
        netValue=Text("—",10,"#969DAE");DockPanel.SetDock(netValue,Dock.Right);netValue.HorizontalAlignment=HorizontalAlignment.Right;activityHeader.Children.Add(netValue);
        activityHeader.Children.Add(Text("Activity · CPU / Memory",11));activity.Children.Add(activityHeader);
        chart.Margin=new Thickness(0,6,0,0);SizeOverviewChart();activity.Children.Add(chart);
        var activityPanel=Panel(activity,new Thickness(0));activityPanel.Padding=new Thickness(10,8,10,8);Body.Children.Add(activityPanel);
        activityPanel.Background=Brush("#252C38");
        ApplyMetricFocus();
        UpdateMetrics();
    }
}
