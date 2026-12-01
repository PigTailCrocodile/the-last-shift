using System;

namespace Shift.V52.P01
{
    // A session projection of an existing journal entry, with no independent persistence.
    public sealed class EvidenceBridge
    {
        public EvidenceBridge(bool alreadyRecorded) => IsRecorded = alreadyRecorded;

        public bool IsRecorded { get; private set; }
        public event Action<bool> AvailabilityChanged;

        public void Observe(bool recorded)
        {
            if (IsRecorded == recorded) return;
            IsRecorded = recorded;
            AvailabilityChanged?.Invoke(recorded);
        }
    }
}
