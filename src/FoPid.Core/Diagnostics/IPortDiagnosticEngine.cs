using FoPid.Core.Model;

namespace FoPid.Core.Diagnostics;

public interface IPortDiagnosticEngine
{
    Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct);
}
