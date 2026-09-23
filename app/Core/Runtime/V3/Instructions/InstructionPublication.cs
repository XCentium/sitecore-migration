using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Instructions
{
    public sealed class InstructionFilePublication
    {
        internal InstructionFilePublication(string path, long instructionCount, long byteCount, bool replacedExistingFile)
        {
            Path = path;
            InstructionCount = instructionCount;
            ByteCount = byteCount;
            ReplacedExistingFile = replacedExistingFile;
        }

        public string Path { get; }
        public long InstructionCount { get; }
        public long ByteCount { get; }
        public bool ReplacedExistingFile { get; }
    }

    public sealed class InstructionPublicationReport
    {
        internal InstructionPublicationReport(IEnumerable<InstructionFilePublication> files)
        {
            Files = (files ?? Enumerable.Empty<InstructionFilePublication>()).ToArray();
        }

        public IReadOnlyList<InstructionFilePublication> Files { get; }
        public long InstructionCount => Files.Sum(file => file.InstructionCount);
    }

    public sealed class InstructionPublicationException : IOException
    {
        internal InstructionPublicationException(
            string message,
            Exception innerException,
            IEnumerable<InstructionFilePublication> committedFiles,
            string failedPath)
            : base(message, innerException)
        {
            CommittedFiles = (committedFiles ?? Enumerable.Empty<InstructionFilePublication>()).ToArray();
            FailedPath = failedPath;
        }

        public IReadOnlyList<InstructionFilePublication> CommittedFiles { get; }
        public string FailedPath { get; }
    }
}
