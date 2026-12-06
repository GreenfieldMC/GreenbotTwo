using GreenbotTwo.Models.GreenfieldApi;
using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;
using NetCord.Rest;

namespace GreenbotTwo.Services.Outbox.Handlers.Redblocks;

// One handler per single-redblock outbox type; each only changes the heading above the redblock's info.

public class RedblockAssignedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockAssignedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.assigned";
    protected override string Heading(Redblock redblock) => $"## You were assigned to **{redblock.Key}**";
}

public class RedblockUnassignedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockUnassignedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.unassigned";
    protected override string Heading(Redblock redblock) => $"## You were unassigned from **{redblock.Key}**";
}

public class RedblockDeletedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockDeletedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.deleted";
    protected override string Heading(Redblock redblock) => $"## **{redblock.Key}** was deleted";
}

public class RedblockCompletedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockCompletedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.completed";
    protected override string Heading(Redblock redblock) => $"## **{redblock.Key}** was marked complete and is waiting for approval";
}

public class RedblockApprovedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockApprovedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.approved";
    protected override string Heading(Redblock redblock) => $"## **{redblock.Key}** was approved";
}

public class RedblockDeniedHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockDeniedHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.denied";
    protected override string Heading(Redblock redblock) => $"## **{redblock.Key}** was denied and is incomplete again";
}

public class RedblockNotifySingleHandler(IGreenfieldApiService apiService, RestClient restClient, IRedblockInfoService infoService, ILogger<RedblockNotifySingleHandler> logger)
    : SingleRedblockDmHandler(apiService, restClient, infoService, logger)
{
    public override string Type => "redblock.notifysingle";
    protected override string Heading(Redblock redblock) => $"## Reminder: you're assigned to **{redblock.Key}**";
}
