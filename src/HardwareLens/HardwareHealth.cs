using System.Management;

namespace HardwareLens;

public static class HardwareHealth
{
    public static List<Dictionary<string,object?>> Query(string scope,string query,List<string> warnings)
    {
        var rows=new List<Dictionary<string,object?>>();
        try
        {
            using var search=new ManagementObjectSearcher(new ManagementScope(scope),new ObjectQuery(query),new System.Management.EnumerationOptions {Timeout=TimeSpan.FromSeconds(5),ReturnImmediately=true});
            using var results=search.Get();
            foreach(ManagementObject item in results)using(item)rows.Add(item.Properties.Cast<PropertyData>().ToDictionary(p=>p.Name,p=>(object?)p.Value,StringComparer.OrdinalIgnoreCase));
        }
        catch(Exception e){warnings.Add(scope+": "+e.Message);}
        return rows;
    }
    public static List<Detail> ParseSmart(byte[] data)
    {
        var rows=new List<Detail>();
        for(int offset=2;offset+12<=data.Length && offset<362;offset+=12)
        {
            int id=data[offset];if(id==0)continue;
            ulong raw=0;for(int j=0;j<6;j++)raw|=(ulong)data[offset+5+j]<<(8*j);
            string name=id switch {5=>"Reallocated Sectors",9=>"Power-On Hours",12=>"Power Cycles",173=>"Wear Leveling",177=>"Wear Leveling",187=>"Reported Uncorrectable Errors",190=>"Airflow Temperature",194=>"Temperature",197=>"Pending Sectors",198=>"Uncorrectable Sectors",199=>"Interface CRC Errors",_=>"Vendor Attribute"};
            rows.Add(new($"{id:X2} · {name}",$"Current {data[offset+3]} · Worst {data[offset+4]} · Raw {raw}"));
        }
        return rows;
    }
    public static Category Drives(List<string> warnings)
    {
        var devices=new List<Device>();
        var disks=Query(@"root\Microsoft\Windows\Storage","SELECT DeviceId,FriendlyName,HealthStatus,MediaType,Size FROM MSFT_PhysicalDisk",warnings);
        foreach(var d in disks)
        {
            string name=d.GetValueOrDefault("FriendlyName")?.ToString() ?? "Storage Device";
            var props=new List<Detail>{new("Device ID",d.GetValueOrDefault("DeviceId")?.ToString() ?? "Unavailable"),new("Provider Health",Convert.ToInt32(d.GetValueOrDefault("HealthStatus") ?? -1) switch {0=>"Healthy",1=>"Warning",2=>"Unhealthy",_=>"Unknown"}),new("Capacity",Inventory.Bytes(Convert.ToUInt64(d.GetValueOrDefault("Size") ?? 0)))};
            devices.Add(new(name,props));
        }
        var counters=Query(@"root\Microsoft\Windows\Storage","SELECT DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected FROM MSFT_StorageReliabilityCounter",warnings);
        if(counters.Count==0)
        {
            // Some storage providers expose counters only through the physical-disk association.
            try
            {
                using var search=new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage","SELECT * FROM MSFT_PhysicalDisk");
                using var results=search.Get();
                foreach(ManagementObject disk in results)using(disk)
                {
                    try
                    {
                        using var related=disk.GetRelated("MSFT_StorageReliabilityCounter","MSFT_PhysicalDiskToStorageReliabilityCounter",null,null,null,null,false,new System.Management.EnumerationOptions {Timeout=TimeSpan.FromSeconds(5)});
                        foreach(ManagementObject counter in related)using(counter)
                        {
                            string[] fields=["DeviceId","Temperature","Wear","PowerOnHours","ReadErrorsUncorrected","WriteErrorsUncorrected"];
                            counters.Add(fields.ToDictionary(f=>f,f=>(object?)counter[f],StringComparer.OrdinalIgnoreCase));
                        }
                    }
                    catch(Exception e){warnings.Add("Reliability counters: "+e.Message);}
                }
            }
            catch(Exception e){warnings.Add("Storage provider associations: "+e.Message);}
        }
        foreach(var counter in counters)
        {
            var id=counter.GetValueOrDefault("DeviceId")?.ToString();var device=devices.FirstOrDefault(d=>d.Details.Any(x=>x.Name=="Device ID" && x.Value==id));
            string Label(string key)=>key switch {"PowerOnHours"=>"Power-On Hours","ReadErrorsUncorrected"=>"Uncorrected Read Errors","WriteErrorsUncorrected"=>"Uncorrected Write Errors","Wear"=>"Wear Consumed (%)","Temperature"=>"Temperature (°C)",_=>key};
            var details=counter.Where(x=>x.Key!="DeviceId").Select(x=>new Detail(Label(x.Key),x.Value?.ToString() ?? "Unavailable")).ToList();
            if(device is not null)device.Details.AddRange(details);else devices.Add(new("Reliability Counters · "+id,details));
        }
        foreach(var status in Query(@"root\wmi","SELECT InstanceName,PredictFailure FROM MSStorageDriver_FailurePredictStatus",warnings))
            devices.Add(new("S.M.A.R.T. Prediction · "+status.GetValueOrDefault("InstanceName"),[new("Failure Predicted",status.GetValueOrDefault("PredictFailure")?.ToString() ?? "Unavailable")]));
        foreach(var data in Query(@"root\wmi","SELECT InstanceName,VendorSpecific FROM MSStorageDriver_FailurePredictData",warnings))
            if(data.GetValueOrDefault("VendorSpecific") is byte[] bytes)devices.Add(new("ATA S.M.A.R.T. · "+data.GetValueOrDefault("InstanceName"),ParseSmart(bytes)));
        return new("Drive Health",devices);
    }
    public static double? BatteryHealth(double? design,double? full)=>design is >0 && full is >0 && design!=uint.MaxValue && full!=uint.MaxValue ? full/design*100 : null;
    public static Category Batteries(List<string> warnings)
    {
        var summary=Query(@"root\cimv2","SELECT Name,DeviceID,EstimatedChargeRemaining,BatteryStatus FROM Win32_Battery",warnings);
        if(summary.Count==0)return new("Battery Health",[]);
        var design=Query(@"root\wmi","SELECT InstanceName,DeviceName,DesignedCapacity,Capabilities FROM BatteryStaticData",warnings);
        var full=Query(@"root\wmi","SELECT InstanceName,FullChargedCapacity FROM BatteryFullChargedCapacity",warnings);
        var cycles=Query(@"root\wmi","SELECT InstanceName,CycleCount FROM BatteryCycleCount",warnings);
        var devices=new List<Device>();
        foreach(var s in summary)
            devices.Add(new(s.GetValueOrDefault("Name")?.ToString() ?? "Battery",[new("Charge Remaining",s.GetValueOrDefault("EstimatedChargeRemaining")+" %"),new("Battery Status Code",s.GetValueOrDefault("BatteryStatus")?.ToString() ?? "Unavailable")]));
        foreach(var d in design)
        {
            string instance=d.GetValueOrDefault("InstanceName")?.ToString() ?? "";
            var f=full.FirstOrDefault(x=>x.GetValueOrDefault("InstanceName")?.ToString()==instance);
            var c=cycles.FirstOrDefault(x=>x.GetValueOrDefault("InstanceName")?.ToString()==instance);
            double? dc=d.GetValueOrDefault("DesignedCapacity") is { } dv ? Convert.ToDouble(dv) : null;
            double? fc=f?.GetValueOrDefault("FullChargedCapacity") is { } fv ? Convert.ToDouble(fv) : null;
            double? health=BatteryHealth(dc,fc);
            bool relative=(Convert.ToUInt32(d.GetValueOrDefault("Capabilities") ?? 0)&0x40000000)!=0;string unit=relative ? " Relative Units" : " mWh";
            devices.Add(new(d.GetValueOrDefault("DeviceName")?.ToString() ?? "Battery Capacity",[new("Design Capacity",dc is double cap && cap!=uint.MaxValue ? cap.ToString("N0")+unit : "Unavailable"),new("Full-Charge Capacity",fc is double fullCap && fullCap!=uint.MaxValue ? fullCap.ToString("N0")+unit : "Unavailable"),new("Capacity Health",health is double h ? $"{h:0.#}%" : "Unavailable"),new("Charge Cycles",c?.GetValueOrDefault("CycleCount")?.ToString() ?? "Unavailable")]));
        }
        return new("Battery Health",devices);
    }
}
