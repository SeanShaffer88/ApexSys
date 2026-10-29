namespace HardwareLens;
public partial class MainWindow
{
    public bool OverviewFitsViewport=>denseFrame is not null && BodyFits;
    public bool OverviewSpacingIsConsistent=>denseFrame is not null && denseFrame.RowDefinitions[1].Height.Value==8 && denseFrame.RowDefinitions[3].Height.Value==8;
    private void SizeOverviewChart()=>ApplyWindowModeLayout();
    private void RenderOverview()=>RenderDenseOverview(false);
}
