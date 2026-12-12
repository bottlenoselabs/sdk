// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobDataUse
{
    public JobDataUse(string name, string kind = "JobData")
    {
        Name = name;
        Kind = kind;
    }

    public string Name { get; }

    public string Kind { get; }

    public Jobs? Jobs { get; set; }

    public JobHandle LastWriter { get; set; }

    public JobHandle[] Readers { get; private set; } = new JobHandle[2];

    public int ReaderCount { get; set; }

    public long FailedCheckFrame { get; set; } = -1;

    public void AddReader(JobHandle reader)
    {
        if (ReaderCount == Readers.Length)
        {
            var readers = Readers;
            Array.Resize(ref readers, readers.Length * 2);
            Readers = readers;
        }

        Readers[ReaderCount++] = reader;
    }

    public void CheckMainThread(bool isWrite)
    {
        Jobs?.CheckMainThreadUse(this, isWrite);
    }
}
