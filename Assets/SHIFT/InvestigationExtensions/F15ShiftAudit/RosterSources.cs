using System;
using System.Linq;
using UnityEngine;

namespace Shift.F15Audit
{
    internal static class RosterSources
    {
        private const string Path = "ShiftV52/F15Roster/";

        [Serializable]
        private sealed class PaperDocument
        {
            public PaperMetadata meta;
            public RosterData.PaperRow[] rows;
            public MarginNote[] marginNotes;
        }

        [Serializable]
        private sealed class PaperMetadata
        {
            public string title, documentId, snapshotVersion, shiftWindowId, displayedAt;
        }

        [Serializable]
        private sealed class MarginNote
        {
            public string visibleText;
        }

        [Serializable]
        private sealed class SignedDocument
        {
            public SignedMetadata meta;
            public RosterData.OfficialRow[] records;
        }

        [Serializable]
        private sealed class SignedMetadata
        {
            public string documentId, shiftWindowId, recordVersion, signedSourceId, signatureStatus, signedAt;
            public bool immutableSnapshot;
        }

        internal static RosterData Load()
        {
            var paperAsset = Resources.Load<TextAsset>(Path + "SourceF15");
            var signedAsset = Resources.Load<TextAsset>(Path + "SourceF01");
            var paper = paperAsset != null ? JsonUtility.FromJson<PaperDocument>(paperAsset.text) : null;
            var archive = signedAsset != null ? JsonUtility.FromJson<SignedDocument>(signedAsset.text) : null;
            if (paper?.meta == null) return null;
            var signature = archive?.meta;
            // These two user-selected records are enabled for the live story here. The supplied JSON stays intact.
            var rows = archive?.records;
            bool verified = signature != null && signature.immutableSnapshot && signature.signatureStatus == "Valid" &&
                !string.IsNullOrWhiteSpace(signature.signedSourceId) &&
                !string.IsNullOrWhiteSpace(signature.recordVersion) &&
                signature.shiftWindowId == paper.meta.shiftWindowId;
            if (verified && rows != null)
            {
                foreach (var row in rows)
                {
                    if (row == null) continue;
                    if (row.recordVersion != signature.recordVersion || row.signedSourceId != signature.signedSourceId)
                        row.queryStatus = "Invalid";
                    const string provisionalLabel = "（临时示例）";
                    if (row.employeeDisplayName?.EndsWith(provisionalLabel, StringComparison.Ordinal) == true)
                        row.employeeDisplayName = null;
                }
            }
            return new RosterData
            {
                available = verified,
                title = paper.meta.title,
                catalogVersion = $"s02|{paper.meta.documentId}|{paper.meta.snapshotVersion}|{signature?.documentId}|{signature?.recordVersion}",
                defaultWindow = paper.meta.shiftWindowId,
                displayedAt = paper.meta.displayedAt,
                signedAt = signature?.signedAt,
                signedDocumentId = signature?.documentId,
                paperDocumentId = paper.meta.documentId,
                authorizedSourceIds = verified ? new[] { signature.signedSourceId } : Array.Empty<string>(),
                marginNotes = paper.marginNotes?.Where(note => !string.IsNullOrWhiteSpace(note?.visibleText))
                    .Select(note => note.visibleText).ToArray(),
                paper = paper.rows,
                official = rows
            };
        }
    }
}
