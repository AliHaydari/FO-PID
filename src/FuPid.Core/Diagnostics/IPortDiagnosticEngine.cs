using FuPid.Core.Model;

namespace FuPid.Core.Diagnostics;

public interface IPortDiagnosticEngine
{
    Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct);
}
