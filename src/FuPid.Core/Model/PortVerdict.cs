namespace FuPid.Core.Model;

public enum PortVerdict
{
    Free,                  // bind succeeded, nothing found
    OccupiedByProcess,     // a socket is bound; we know the PID
    OccupiedByHttpSys,     // http.sys (PID 4 / System) owns it; real owner in servicestate
    BlockedByExclusion,    // inside an excluded port range — NO process exists
    BlockedByReservation,  // registry ReservedPorts / persistent netsh reservation
    BlockedPrivileged,     // AccessDenied with no exclusion/reservation explanation
    OccupiedByPortProxy,   // netsh portproxy listener
    Indeterminate          // the probe returned something we do not model
}
