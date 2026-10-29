namespace HardwareLens;

public sealed record SnapshotChange(string Component,string Property,string Before,string After);
public static class SnapshotTools
{
    public static Snapshot Redact(Snapshot s)
    {
        bool Sensitive(string name)=>new[]{"serial","mac address","ip address","gateway","dns","system directory","username","computer name"}.Any(key=>name.Contains(key,StringComparison.OrdinalIgnoreCase));
        return new Snapshot {CapturedAt=s.CapturedAt,Machine="[Redacted]",IsRedacted=true,Sample=s.Sample,
            Warnings=s.Warnings.Count>0 ? ["Collection warnings omitted from privacy-safe report."] : [],
            Categories=s.Categories.Select(c=>new Category(c.Name,c.Devices.Select(d=>new Device(d.Name,d.Details.Select(p=>new Detail(p.Name,Sensitive(p.Name) ? "[Redacted]" : string.IsNullOrWhiteSpace(s.Machine) ? p.Value : p.Value.Replace(s.Machine,"[Redacted]",StringComparison.OrdinalIgnoreCase))).ToList())).ToList())).ToList()};
    }
    public static List<SnapshotChange> Compare(Snapshot before,Snapshot after)
    {
        Dictionary<(string Component,string Property),string> Flatten(Snapshot s)
        {
            var result=new Dictionary<(string,string),string>();
            foreach(var c in s.Categories)
            for(int i=0;i<c.Devices.Count;i++)
            {
                var d=c.Devices[i];string component=$"{c.Name} / Device {i+1}";
                result[(component,"Device")]=d.Name;
                foreach(var p in d.Details)result[(component,p.Name)]=p.Value;
            }
            return result;
        }
        var left=Flatten(before);var right=Flatten(after);
        return left.Keys.Union(right.Keys).OrderBy(k=>k.Component).ThenBy(k=>k.Property).Where(k=>left.GetValueOrDefault(k)!=right.GetValueOrDefault(k))
            .Select(k=>new SnapshotChange(k.Component,k.Property,left.GetValueOrDefault(k,"[Not Present]"),right.GetValueOrDefault(k,"[Not Present]"))).ToList();
    }
}
