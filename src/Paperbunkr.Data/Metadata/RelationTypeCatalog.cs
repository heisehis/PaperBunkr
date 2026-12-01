using System.Collections.Generic;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum RelationDirectionality
{
    Symmetric,
    Directional
}

public sealed record RelationTypeInfo(RelationDirectionality Directionality, RelationType InverseType);

public static class RelationTypeCatalog
{
    public static readonly IReadOnlyDictionary<RelationType, RelationTypeInfo> All = new Dictionary<RelationType, RelationTypeInfo>
    {
        [RelationType.Prequel] = new(RelationDirectionality.Directional, RelationType.Sequel),
        [RelationType.Sequel] = new(RelationDirectionality.Directional, RelationType.Prequel),
        [RelationType.Adaptation] = new(RelationDirectionality.Directional, RelationType.SourceMaterial),
        [RelationType.SourceMaterial] = new(RelationDirectionality.Directional, RelationType.Adaptation),
        [RelationType.Contains] = new(RelationDirectionality.Directional, RelationType.CollectedFrom),
        [RelationType.CollectedFrom] = new(RelationDirectionality.Directional, RelationType.Contains),

        [RelationType.TieIn] = new(RelationDirectionality.Directional, RelationType.MainEventSeries),
        [RelationType.MainEventSeries] = new(RelationDirectionality.Directional, RelationType.TieIn),

        [RelationType.SideStory] = new(RelationDirectionality.Directional, RelationType.SideStory),
        [RelationType.SpinOff] = new(RelationDirectionality.Directional, RelationType.SpinOff),
        [RelationType.Remake] = new(RelationDirectionality.Directional, RelationType.Remake),
        [RelationType.Compilation] = new(RelationDirectionality.Directional, RelationType.Compilation),
        [RelationType.Continuation] = new(RelationDirectionality.Directional, RelationType.Continuation),
        [RelationType.Reboot] = new(RelationDirectionality.Directional, RelationType.Reboot),
        [RelationType.Reimagining] = new(RelationDirectionality.Directional, RelationType.Reimagining),

        [RelationType.SameUniverse] = new(RelationDirectionality.Symmetric, RelationType.SameUniverse),
        [RelationType.SharedUniverse] = new(RelationDirectionality.Symmetric, RelationType.SharedUniverse),
        [RelationType.SameContinuity] = new(RelationDirectionality.Symmetric, RelationType.SameContinuity),
        [RelationType.Crossover] = new(RelationDirectionality.Symmetric, RelationType.Crossover),
        [RelationType.SharedCharacters] = new(RelationDirectionality.Symmetric, RelationType.SharedCharacters),
        [RelationType.Similar] = new(RelationDirectionality.Symmetric, RelationType.Similar),
        [RelationType.Related] = new(RelationDirectionality.Symmetric, RelationType.Related),

        [RelationType.AlternateStory] = new(RelationDirectionality.Symmetric, RelationType.AlternateStory),
        [RelationType.AlternateVersion] = new(RelationDirectionality.Symmetric, RelationType.AlternateVersion),
        [RelationType.ParallelStory] = new(RelationDirectionality.Symmetric, RelationType.ParallelStory),
        [RelationType.DifferentEdition] = new(RelationDirectionality.Symmetric, RelationType.DifferentEdition),
        [RelationType.Variant] = new(RelationDirectionality.Symmetric, RelationType.Variant),
        [RelationType.SecondPrinting] = new(RelationDirectionality.Symmetric, RelationType.SecondPrinting),
        [RelationType.Other] = new(RelationDirectionality.Symmetric, RelationType.Other),
    };
}
