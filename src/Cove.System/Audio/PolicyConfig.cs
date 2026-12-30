using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace Cove.SystemModules.Audio;

// UNDOCUMENTED Windows interface, approved for card S-11 (CLAUDE.md 10.5). Microsoft publishes no way to
// change the default audio device; Windows' own Sound panel uses this one, as do EarTrumpet and
// SoundSwitch. A Windows update could change it, so a failure is reported and the Mixer keeps a button to
// Windows' Sound settings.
//
// The order of the methods is the interface's layout. The ones Cove doesn't use only hold their places:
// they are declared without their real parameters and must never be called.
[ComImport]
[Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    [PreserveSig]
    int GetMixFormat();

    [PreserveSig]
    int GetDeviceFormat();

    [PreserveSig]
    int ResetDeviceFormat();

    [PreserveSig]
    int SetDeviceFormat();

    [PreserveSig]
    int GetProcessingPeriod();

    [PreserveSig]
    int SetProcessingPeriod();

    [PreserveSig]
    int GetShareMode();

    [PreserveSig]
    int SetShareMode();

    [PreserveSig]
    int GetPropertyValue();

    [PreserveSig]
    int SetPropertyValue();

    /// <summary>Makes a device the default for one of Windows' roles. Returns an HRESULT.</summary>
    [PreserveSig]
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, Role role);

    [PreserveSig]
    int SetEndpointVisibility();
}

// The Windows class that implements IPolicyConfig.
[ComImport]
[Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
internal class PolicyConfigClient
{
}
