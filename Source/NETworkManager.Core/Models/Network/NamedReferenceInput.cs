using System;
using System.Collections.Generic;
using System.Linq;

namespace NETworkManager.Models.Network;

/// <summary>
///     Item that can be entered by its name in an input with several entries (e.g. a port profile in a ports input)
///     and is saved as a reference to its ID (see <see cref="NamedReferenceInput" />).
/// </summary>
public interface INamedReference
{
    /// <summary>
    ///     Internal ID, kept when the item is renamed.
    /// </summary>
    Guid Id { get; }

    /// <summary>
    ///     Name that is entered in the input.
    /// </summary>
    string Name { get; }
}

/// <summary>
///     Input with entries separated by ";" (e.g. "Webserver; 8080"), where an entry can be the name of an item (e.g. a
///     port profile or DNS server profile). The names can be replaced by references to the ID of the item (e.g.
///     "{8f1c...}; 8080"), so a profile still finds the item after it was renamed.
/// </summary>
public static class NamedReferenceInput
{
    /// <summary>
    ///     Separator of the entries of an input.
    /// </summary>
    public const char EntrySeparator = ';';

    /// <summary>
    ///     Finds an item by its name (case-insensitive, leading / trailing spaces are ignored).
    /// </summary>
    /// <param name="items">Items.</param>
    /// <param name="name">Name of the item.</param>
    /// <returns>Item, or null if there is none with the name.</returns>
    public static T FindByName<T>(IEnumerable<T> items, string name) where T : class, INamedReference
    {
        var trimmedName = name?.Trim();

        return string.IsNullOrEmpty(trimmedName)
            ? null
            : items.FirstOrDefault(x => string.Equals(x.Name?.Trim(), trimmedName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Saved values of an input whose reference can't be found (e.g. a profile file from another computer without
    ///     the port profile / DNS server): the dialog shows the saved values (decoded input) and keeps the reference
    ///     when it is saved without a change of the input, so the reference still works on the other computer.
    /// </summary>
    /// <param name="DecodedInput">Input shown in the dialog (the saved values).</param>
    /// <param name="Value">Saved values (e.g. ports, servers).</param>
    /// <param name="Input">Saved input with the references.</param>
    public sealed record Unresolved<TValue>(string DecodedInput, TValue Value, string Input)
    {
        /// <summary>
        ///     Encodes the input of the dialog, or keeps the saved values and references if the input wasn't changed.
        /// </summary>
        /// <param name="unresolved">Saved values of a reference that can't be found, null if there is none.</param>
        /// <param name="input">Input of the dialog.</param>
        /// <param name="encode">Encodes a changed input (e.g. <c>PortProfile.Encode</c>).</param>
        /// <returns>Values and input with references to save.</returns>
        public static (TValue Value, string Input) EncodeOrKeep(Unresolved<TValue> unresolved, string input,
            Func<string, (TValue Value, string Input)> encode)
        {
            return unresolved != null && string.Equals(input?.Trim(), unresolved.DecodedInput?.Trim(),
                StringComparison.Ordinal)
                ? (unresolved.Value, unresolved.Input)
                : encode(input);
        }
    }

    /// <summary>
    ///     Replaces the name of a renamed item in an input (e.g. the last used input "Cloudflare; 9.9.9.9" after
    ///     "Cloudflare" was renamed to "CF" -> "CF; 9.9.9.9"), or removes it if it was deleted (newName null). The
    ///     input is unchanged if it doesn't contain the name.
    /// </summary>
    /// <param name="input">Input.</param>
    /// <param name="oldName">Old name of the item (case-insensitive, leading / trailing spaces are ignored).</param>
    /// <param name="newName">New name of the item, null to remove the entry.</param>
    /// <returns>Input with the new name.</returns>
    public static string ReplaceName(string input, string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(oldName))
            return input;

        var entries = input.Split(EntrySeparator);

        bool IsOldName(string entry) =>
            string.Equals(entry.Trim(), oldName.Trim(), StringComparison.OrdinalIgnoreCase);

        if (!entries.Any(IsOldName))
            return input;

        return string.Join("; ", entries
            .Select(entry => IsOldName(entry) ? newName?.Trim() : entry.Trim())
            .Where(entry => !string.IsNullOrEmpty(entry)));
    }

    /// <summary>
    ///     Replaces the names of items in an input by references to their ID (e.g. "Webserver; 8080" ->
    ///     "{8f1c...}; 8080"). Entries without an item (or an item without an ID) are kept, trimmed.
    /// </summary>
    /// <param name="input">Input.</param>
    /// <param name="findItem">Gets the item an entry is replaced by, null to keep the entry.</param>
    /// <returns>Input with references, null if it contains no item.</returns>
    public static string EncodeReferences<T>(string input, Func<string, T> findItem) where T : class, INamedReference
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var hasReference = false;
        List<string> entries = [];

        foreach (var entry in input.Split(EntrySeparator))
        {
            var item = findItem(entry);

            if (item == null || item.Id == Guid.Empty)
            {
                entries.Add(entry.Trim());
                continue;
            }

            entries.Add(item.Id.ToString("B"));
            hasReference = true;
        }

        return hasReference ? string.Join("; ", entries) : null;
    }

    /// <summary>
    ///     Replaces the references in an input (see <see cref="EncodeReferences{T}" />) by the current names of the
    ///     items (e.g. "{8f1c...}; 8080" -> "Webserver; 8080").
    /// </summary>
    /// <param name="inputWithReferences">Input with references.</param>
    /// <param name="items">Items.</param>
    /// <param name="input">Input with the names of the items, null if an item was not found.</param>
    /// <returns>True if every referenced item was found.</returns>
    public static bool TryDecodeReferences<T>(string inputWithReferences, IEnumerable<T> items, out string input)
        where T : class, INamedReference
    {
        input = null;

        if (string.IsNullOrWhiteSpace(inputWithReferences))
            return false;

        var itemList = items as IList<T> ?? [.. items];
        List<string> entries = [];

        foreach (var entry in inputWithReferences.Split(EntrySeparator))
        {
            if (!Guid.TryParseExact(entry.Trim(), "B", out var id))
            {
                entries.Add(entry.Trim());
                continue;
            }

            var item = itemList.FirstOrDefault(x => x.Id == id);

            if (item == null)
                return false;

            entries.Add(item.Name);
        }

        input = string.Join("; ", entries);

        return true;
    }
}
