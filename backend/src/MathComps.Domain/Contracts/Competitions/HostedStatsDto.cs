namespace MathComps.Domain.Contracts.Competitions;

/// <summary>
/// What the program's finished groups left behind, a school year at a time, and which groups are still being
/// marked.
/// </summary>
/// <param name="SchoolYears">
/// Every school year holding a finished group, the newest first. A year in which nobody talked a problem through
/// still stands, with nothing counted.
/// </param>
/// <param name="GroupsBeingMarked">
/// The finished groups, by <see cref="HostedGroupDto.Slug"/>, in which some problem a student wrote about still
/// waits on its final mark.
/// </param>
public record HostedStatsDto(IReadOnlyList<SchoolYearStatsDto> SchoolYears, IReadOnlyList<string> GroupsBeingMarked);
