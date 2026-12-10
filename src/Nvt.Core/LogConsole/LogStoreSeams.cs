// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.LogConsole;

internal sealed record LogStoreSeams(Action<LogStoreStep> ApplyStep, TimeProvider? TimeProvider = null);

internal enum LogStoreStep
{
    BeforeInitialLease,
    AfterInitialLease,
    BeforeRingEnqueue,
    AfterRingEnqueue,
    AfterGroupEnqueue,
    AfterRingDequeue,
    BeforeReleaseRegistration,
    BeforeRemovalRegistration,
    AfterPublicationLease,
    BeforePublicationInstallation,
}
