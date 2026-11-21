using System;
using System.Collections.Generic;
using System.Linq;
using NikooSystem.Models.Store;

namespace NikooSystem.Helpers
{
    /// <summary>One selectable attribute on a product page, such as size or color.</summary>
    public sealed class ProductChoiceGroup
    {
        public int AttributeId { get; set; }
        public string Name { get; set; }
        public List<string> Options { get; set; } = new List<string>();
        /// <summary>Value stored on the product, pre-selected when it is one of the options.</summary>
        public string Selected { get; set; }
    }

    /// <summary>Which select-attribute options a customer can pick for one product.</summary>
    public static class ProductChoices
    {
        public static List<ProductChoiceGroup> For(StoreProduct product, IEnumerable<StoreAttributeDef> defs)
        {
            var byId = (defs ?? Enumerable.Empty<StoreAttributeDef>()).GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
            var list = new List<ProductChoiceGroup>();
            foreach (var attr in product?.Attributes ?? new List<StoreProductAttribute>())
            {
                if (attr == null || attr.AttributeId <= 0 || string.IsNullOrWhiteSpace(attr.Value)) continue;
                StoreAttributeDef def;
                if (!byId.TryGetValue(attr.AttributeId, out def) || def.InputType != "select") continue;

                var stored = StoreAttributeDef.SplitStored(attr.Value);
                var defined = def.OptionItems();
                List<string> options;
                string selected = null;
                if (def.AllowMultiple || stored.Count > 1)
                {
                    options = defined.Count == 0
                        ? stored
                        : defined.Where(item => stored.Contains(item)).Concat(stored.Where(item => !defined.Contains(item))).ToList();
                    if (options.Count == 1) selected = options[0];
                }
                else
                {
                    options = defined.Count > 0 ? defined : stored;
                    if (stored.Count == 1 && options.Contains(stored[0])) selected = stored[0];
                    else if (options.Count == 1) selected = options[0];
                }
                if (options.Count == 0) continue;
                list.Add(new ProductChoiceGroup
                {
                    AttributeId = attr.AttributeId,
                    Name = string.IsNullOrWhiteSpace(def.Name) ? attr.Name : def.Name,
                    Options = options,
                    Selected = selected
                });
            }
            return list;
        }

        /// <summary>Validates the posted picks and returns the text stored on the cart line. The error is empty when the picks are usable.</summary>
        public static string Read(IList<ProductChoiceGroup> groups, Func<int, string> posted, out string error)
        {
            error = null;
            var parts = new List<string>();
            foreach (var group in groups ?? new List<ProductChoiceGroup>())
            {
                var value = (posted(group.AttributeId) ?? "").Trim();
                if (value.Length == 0) value = group.Options.Count == 1 ? group.Options[0] : group.Selected;
                if (string.IsNullOrEmpty(value) || !group.Options.Contains(value))
                {
                    error = group.Name + " را انتخاب کنید.";
                    return null;
                }
                parts.Add(group.Name + ": " + value);
            }
            var text = string.Join("، ", parts);
            return text.Length == 0 ? null : (text.Length > 400 ? text.Substring(0, 400) : text);
        }

        public static string WithChoice(string title, string choice)
        {
            return string.IsNullOrWhiteSpace(choice) ? title : title + " (" + choice + ")";
        }
    }
}
