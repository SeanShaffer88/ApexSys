namespace HardwareLens;
public partial class MainWindow
{
    public bool OverviewFitsViewport=>(IsSimulation ? denseFrame is not null : dashboardFrame is not null) && BodyFits;
    public bool OverviewSpacingIsConsistent=>IsSimulation ? denseFrame is not null && denseFrame.RowDefinitions[1].Height.Value==8 && denseFrame.RowDefinitions[3].Height.Value==8 : dashboardFrame is not null && dashboardFrame.RowDefinitions[1].Height.Value==8 && dashboardFrame.RowDefinitions[3].Height.Value==8;
    private void SizeOverviewChart()=>ApplyWindowModeLayout();
    private void RenderOverview()=>RenderDashboardOverview();
}
