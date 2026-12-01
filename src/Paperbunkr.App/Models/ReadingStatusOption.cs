using FluentIcons.Common;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ReadingStatusOption(ReadingStatus Value, string Label, Symbol Glyph, bool IsChecked);
