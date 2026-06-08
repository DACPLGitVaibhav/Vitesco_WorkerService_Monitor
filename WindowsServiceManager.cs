

using System.Diagnostics;
using System.Management;
using System.ServiceProcess;

namespace WorkerService2.Services
{
    public class WindowsServiceManager
    {
        public bool StartService(string serviceName)
        {
            try
            {
                if (!ServiceExists(serviceName))
                    return false;
                using (ServiceController sc = new ServiceController(serviceName))
                {
                    if (sc.Status == ServiceControllerStatus.Running)
                        return true;
                    if(sc.Status == ServiceControllerStatus.StartPending|| sc.Status == ServiceControllerStatus.StopPending)
                    {
                        bool result = KillServiceProcess(serviceName);
                        if(!result)
                            return false;
                    }
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));

                    return sc.Status == ServiceControllerStatus.Running;
                }
            }
            catch
            {
                return false;
            }
        }

        public bool StopService(string serviceName)
        {
            try
            {
                if (!ServiceExists(serviceName))
                    return false;
                using (ServiceController sc = new ServiceController(serviceName))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped)
                        return true;
                    if (sc.Status == ServiceControllerStatus.StopPending || sc.Status == ServiceControllerStatus.StartPending)
                    {
                        bool result = KillServiceProcess(serviceName);
                        if (!result)
                            return false;
                    }
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));

                    return sc.Status == ServiceControllerStatus.Stopped;
                }
            }
            catch
            {
                return false;
            }
        }

        public bool RestartService(string serviceName)
        {
            try
            {
                if (!ServiceExists(serviceName))
                    return false;
                using (ServiceController sc = new ServiceController(serviceName))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    }
                    if(sc.Status == ServiceControllerStatus.StopPending || sc.Status == ServiceControllerStatus.StartPending)
                    {
                        bool result = KillServiceProcess(serviceName);
                        if (!result)
                            return false;
                    }
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));

                    return sc.Status == ServiceControllerStatus.Running;
                }
            }
            catch
            {
                return false;
            }
        }

        public string GetServiceStatus(string serviceName)
        {
            try
            {
                if (!ServiceExists(serviceName))
                    return "false";

                using (ServiceController sc = new ServiceController(serviceName))
                {
                    return sc.Status.ToString();
                }
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
        public bool ServiceExists(string serviceName)
        {
            return ServiceController.GetServices()
                .Any(service =>
                    service.ServiceName.Equals(
                        serviceName,
                        StringComparison.OrdinalIgnoreCase));
        }
     

        public  bool KillServiceProcess(string serviceName)
    {
        try
        {
            int pid = 0;

            using (var searcher = new ManagementObjectSearcher(
                $"SELECT ProcessId FROM Win32_Service WHERE Name='{serviceName}'"))
            {
                foreach (ManagementObject obj in searcher.Get())
                {
                    pid = Convert.ToInt32(obj["ProcessId"]);
                    break;
                }
            }

            if (pid > 0)
            {
                Process process = Process.GetProcessById(pid);
                process.Kill(true); // kill entire process tree
                process.WaitForExit(5000);

                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}
}