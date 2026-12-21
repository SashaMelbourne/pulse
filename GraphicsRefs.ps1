# Load these assemblies from the executable only when a non-NVML GPU is selected.
$gpuLibraries=@('LibreHardwareMonitorLib','BlackSharp.Core','DiskInfoToolkit','HidSharp','RAMSPDToolkit-NDD','System.Buffers','System.Memory','System.Numerics.Vectors','System.Runtime.CompilerServices.Unsafe')
$graphics=@('/r:System.Management.dll','/r:lhm\LibreHardwareMonitorLib.dll','Graphics.cs')
$graphics+=@($gpuLibraries | ForEach-Object { "/resource:lhm\$_.dll,lib.$_.dll" })
