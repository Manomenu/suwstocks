using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Suwbackkit.Postgres;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Basics;
using Suwstocks.Ontology.Companies;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;

namespace Suwstocks.Ontology;

public static class OntologyServices
{
    public static IServiceCollection AddOntology(this IServiceCollection services, IConfiguration configuration, bool migrateOnStart)
    {
        services.AddDatabase(configuration, migrateOnStart);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ActionPipeline>();
        services.AddSingleton<ActionRegistry>();
        services.AddSingleton<Journal>();
        services.AddSingleton<CompanyStore>();
        services.AddSingleton<RegisteredAction, AddCompany>();
        services.AddSingleton<RegisteredAction, StopFollowingCompany>();
        services.AddSingleton<ResearchStore>();
        services.AddSingleton<RegisteredAction, ResearchCompany>();
        services.AddSingleton<RegisteredAction, SetDailyBudget>();
        services.AddSingleton<RegisteredAction, FinishResearch>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<KnowledgeStore>();
        services.AddSingleton<EventStore>();
        services.AddSingleton<KnowledgeSearch>();
        services.AddSingleton<TranscriptStore>();
        services.AddSingleton<RegisteredAction, KeepTranscript>();
        services.AddSingleton<ConsensusStore>();
        services.AddSingleton<RegisteredAction, KeepConsensus>();
        services.AddSingleton<RegisteredAction, RecordObservation>();
        services.AddSingleton<RegisteredAction, RecordEvent>();
        services.AddSingleton<RegisteredAction, RecordInsiderTrade>();
        services.AddSingleton<RegisteredAction, RecordPromise>();
        services.AddSingleton<RegisteredAction, MergeEvents>();
        services.AddSingleton<RegisteredAction, SplitEvent>();
        services.AddSingleton<ThesisStore>();
        services.AddSingleton<RegisteredAction, StartFollowingCompany>();
        services.AddSingleton<RegisteredAction, ProposeThesisChange>();
        services.AddSingleton<RegisteredAction, ChangeThesis>();
        services.AddSingleton<RegisteredAction, AcceptProposal>();
        services.AddSingleton<RegisteredAction, RejectProposal>();
        services.AddSingleton<RegisteredAction, ChangeAssumptionState>();
        services.AddSingleton<RegisteredAction, ReportNoThesis>();
        services.AddSingleton<ThreadStore>();
        services.AddSingleton<RegisteredAction, AssignVerdict>();
        services.AddSingleton<RegisteredAction, OpenThread>();
        services.AddSingleton<RegisteredAction, ExtendThread>();
        services.AddSingleton<RegisteredAction, CloseThread>();
        services.AddSingleton<RegisteredAction, ReopenThread>();
        services.AddSingleton<RegisteredAction, MarkAsRead>();
        services.AddSingleton<RegisteredAction, MarkAsUnread>();
        services.AddSingleton<BasicsStore>();
        services.AddSingleton<RegisteredAction, RecordBasics>();
        return services;
    }
}
