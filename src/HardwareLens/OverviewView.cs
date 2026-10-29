using System.Windows;
using System.Windows.Controls;

namespace HardwareLens;

public partial class MainWindow
{
    private Border? overviewSummary;
    private Grid? overviewMetrics;
    private Border? overviewActivity;
    public bool OverviewFitsViewport => overviewSummary is not null && ContentScroll.ScrollableHeight < 1 &&
        overviewSummary.TranslatePoint(new Point(0,overviewSummary.ActualHeight),ContentScroll).Y <= ContentScroll.ActualHeight+1;
    public bool OverviewSpacingIsConsistent => overviewMetrics is not null && overviewSummary is not null && overviewActivity is not null &&
        Math.Abs(overviewSummary.TranslatePoint(new Point(),Body).Y-overviewMetrics.TranslatePoint(new Point(0,overviewMetrics.ActualHeight),Body).Y-8)<0.5 &&
        Math.Abs(overviewActivity.TranslatePoint(new Point(),Body).Y-overviewSummary.TranslatePoint(new Point(0,overviewSummary.ActualHeight),Body).Y-8)<0.5;

    private void SizeOverviewChart()
    {
        if(category=="Overview" && string.IsNullOrWhiteSpace(SearchBox.Text))
            chart.Height=Math.Clamp(ContentScroll.ActualHeight-322,46,120);
    }
    private void RenderOverview()
    {
        overviewTiles.Clear();
        var metrics=new Grid {Margin=new Thickness(0,0,0,8)};
        overviewMetrics=metrics;
        for(int i=0;i<settings.OverviewCards.Count;i++)metrics.ColumnDefinitions.Add(new ColumnDefinition());
        (Border Card,TextBlock Value,StackPanel Footer) Metric(string label,int column)
        {
            var stack=new StackPanel();stack.Children.Add(Text(label,10,"#A0A7B9"));
            var value=Text("—",24);value.Margin=new Thickness(0,1,0,1);stack.Children.Add(value);
            var footer=new StackPanel {Orientation=Orientation.Horizontal};stack.Children.Add(footer);
            var card=Panel(stack,new Thickness(0,0,column==settings.OverviewCards.Count-1 ? 0 : 8,0));card.Padding=new Thickness(10,8,10,8);card.Height=84;
            var tile=MetricTile(label,card);Grid.SetColumn(tile,column);metrics.Children.Add(tile);return(card,value,footer);
        }
        cpuValue=memoryValue=temperatureValue=memoryHint=temperatureHint=gpuTemperatureValue=gpuUsageValue=gpuHint=null;
        vramValue=vramHint=networkCardValue=networkCardHint=storageCardValue=storageCardHint=null;
        for(int index=0;index<settings.OverviewCards.Count;index++)
        {
            string name=settings.OverviewCards[index];var metric=Metric(name,index);
            if(name=="CPU")
            {
                cpuValue=metric.Value;metric.Footer.Children.Add(Text("Temp  ",10,"#969DAE"));temperatureValue=Text("—",12);temperatureHint=Text("Waiting for a reading",11);temperatureValue.ToolTip=temperatureHint;metric.Footer.Children.Add(temperatureValue);metric.Card.ToolTip=First("Processor");
            }
            else if(name=="GPU")
            {
                gpuUsageValue=metric.Value;metric.Footer.Children.Add(Text("Temp  ",10,"#969DAE"));gpuTemperatureValue=Text("—",12);metric.Footer.Children.Add(gpuTemperatureValue);gpuHint=Text("Waiting for a reading",11);metric.Card.ToolTip=gpuHint;
            }
            else if(name=="Memory"){memoryValue=metric.Value;memoryHint=Text("—",10,"#969DAE");metric.Footer.Children.Add(memoryHint);}
            else if(name=="VRAM"){vramValue=metric.Value;vramHint=Text("—",10,"#969DAE");metric.Footer.Children.Add(vramHint);}
            else if(name=="Network"){networkCardValue=metric.Value;networkCardValue.FontSize=19;networkCardHint=Text("—",10,"#969DAE");metric.Footer.Children.Add(networkCardHint);}
            else if(name=="Storage"){storageCardValue=metric.Value;storageCardHint=Text("System Drive",10,"#969DAE");metric.Footer.Children.Add(storageCardHint);}
        }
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
        var legend=new StackPanel {Orientation=Orientation.Horizontal};legend.Children.Add(Text("Activity",12));
        void Series(string name,System.Windows.Media.Brush color,bool dashed)
        {
            var item=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(14,0,0,0)};
            var swatch=new System.Windows.Shapes.Line {X1=0,X2=16,Y1=3,Y2=3,Width=16,Height=6,Stroke=color,StrokeThickness=2,VerticalAlignment=VerticalAlignment.Center};
            if(dashed)swatch.StrokeDashArray=new System.Windows.Media.DoubleCollection {4,3};
            item.Children.Add(swatch);var label=Text(name,11,"#A4ADBF");label.Margin=new Thickness(5,0,0,0);item.Children.Add(label);legend.Children.Add(item);
        }
        Series("CPU",UiPalette.CpuBrush,false);Series("Memory",UiPalette.MemoryBrush,true);
        activityHeader.Children.Add(legend);activity.Children.Add(activityHeader);
        System.Windows.Automation.AutomationProperties.SetName(chart,"CPU Utilization: Solid Crimson Line; Memory Utilization: Dashed Gray Line");
        chart.Margin=new Thickness(0,6,0,0);SizeOverviewChart();activity.Children.Add(chart);
        var activityPanel=Panel(activity,new Thickness(0));activityPanel.Padding=new Thickness(10,8,10,8);Body.Children.Add(activityPanel);
        overviewActivity=activityPanel;
        activityPanel.Background=Brush("#252C38");
        ApplyMetricFocus();
        UpdateMetrics();
    }
}
