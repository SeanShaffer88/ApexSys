namespace HardwareLens;

public sealed record SnapshotChange(string Component,string Property,string Before,string After);
public static class SnapshotTools
{
    public static Snapshot Redact(Snapshot s)
    {
        bool Sensitive(string name)=>new[]{"serial","mac address","ip address","gateway","dns","system directory","username","computer name","instancename","instance name","pnp","device instance","device-instance"}.Any(key=>name.Contains(key,StringComparison.OrdinalIgnoreCase));
        var identifiers=s.Categories.SelectMany(c=>c.Devices).SelectMany(d=>d.Details).Where(p=>Sensitive(p.Name)).Select(p=>p.Value).Append(s.Machine).Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(v=>v.Length).ToArray();
        string Sanitize(string text)
        {
            foreach(string identifier in identifiers)text=text.Replace(identifier,"[Redacted]",StringComparison.OrdinalIgnoreCase);
            return text;
        }
        string DeviceName(string name,int ordinal)
        {
            foreach(string prefix in new[]{"S.M.A.R.T. Prediction · ","ATA S.M.A.R.T. · "})
                if(name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return prefix+"Device "+ordinal;
            return Sanitize(name);
        }
        return new Snapshot {CapturedAt=s.CapturedAt,Machine="[Redacted]",IsRedacted=true,Sample=s.Sample is { } sample ? sample with {Sensors=sample.Sensors.Select(sensor=>sensor with {Hardware=Sanitize(sensor.Hardware),Name=Sanitize(sensor.Name)}).ToList()} : null,
            Warnings=s.Warnings.Count>0 ? ["Collection warnings omitted from privacy-safe report."] : [],
            Categories=s.Categories.Select(c=>new Category(Sanitize(c.Name),c.Devices.Select((d,i)=>new Device(DeviceName(d.Name,i+1),d.Details.Select(p=>new Detail(Sanitize(p.Name),Sensitive(p.Name) ? "[Redacted]" : Sanitize(p.Value))).ToList())).ToList())).ToList()};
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
