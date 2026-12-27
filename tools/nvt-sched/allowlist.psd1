# Copyright (c) 2026 Dennis Liu. All rights reserved.
@{
    'commander-tick' = @{
        Identity = 'CurrentUser'
        Trigger = 'IntervalAndLogon'
        TimeLimit = 'PT5M'
        Script = 'tick-shadow.ps1'
        Description = '觀察 session、佇列、磁碟與額度快取，每 {0} 分鐘及登入時執行；每週一 08:30 後產生排程清單。腳本：{1}（由 nvt-sched-runner.ps1 執行）；維護：commander。Observe session, queue, disk and quota caches every {0} minutes and at logon; audit tasks weekly after Monday 08:30. Script: {1} via nvt-sched-runner.ps1. Maintainer: commander.'
        # tick-shadow returns 10 when it observes a new change.
        SuccessExitCodes = @(0, 10)
    }
    'net-failover' = @{
        Identity = 'System'
        Trigger = 'Startup'
        # No limit: the script stays running.
        TimeLimit = 'PT0S'
        # Relative to Program Files. Its installer copies it there.
        Script = 'net-failover\net-failover.ps1'
        Arguments = '-AdapterMatch "Realtek PCIe GbE"'
        Description = '乙太網路沒有對外網路時改走 Wi-Fi；開機時啟動並常駐。腳本：{0}；維護：commander。Prefer Ethernet and fall back to Wi-Fi when Ethernet has no internet; starts at boot and stays running. Script: {0}. Maintainer: commander.'
    }
}
