---
verified: 2026-11-29
pins:
  - external EF-Core 11.0.0
  - Microsoft.EntityFrameworkCore.Sqlite 10.0.12
source: a model without TypeKit, HasKey(c => c.Id.Value) over a record struct with one getter-only member and HasIndex("Address.PostalCode") over a class, on SQLite with EF Core 10.0.12 and 11.0.0; https://learn.microsoft.com/ef/core/what-is-new/ef-core-11.0/whatsnew (updated 2026-08-10), "Keys and indexes can now use scalar properties nested inside non-collection complex types", with HasKey(c => c.CustomerId.Value) as its example
turned-on: issue 301 and decision 137 (a value object written as a key path was mapped as a complex type), and check 1 of issue 215 (KeyShapes' ComplexTypeMember)
test: test/CodoMetis.TypeKit.Facts/KB077.cs
---

# KB-077. EF Core 11 takes a property path in a key or an index and maps what the path goes through as a complex type

`HasKey(c => c.Id.Value)`, `HasIndex(c => c.Address.PostalCode)` and the same paths by name
(`HasIndex("Address.PostalCode")`) are refused by EF Core 10, an `ArgumentException`, "is not a valid member access
expression". EF Core 11 accepts them: each member before the last becomes a complex property of the entity, the last
a property of that complex type, and the key or the index is on it.

- The complex property is made by the path alone, with nothing else configured. A wrapper struct whose one member
  has no setter is taken too: `HasKey(c => c.Id.Value)` over `record struct Wrapper` gives the entity the complex
  property `Id`, the key `Value` and the column `Id_Value`, generated as an `int` key is (`AUTOINCREMENT` on SQLite).
- An explicit `ComplexProperty(c => c.Id)` over the same struct is refused on both versions, "has no properties
  defined": the convention finds no member with a setter, where the path names the member itself.
- A key on a member of a complex type the application declares, `HasKey(c => c.Identity.Id)`, is generated as a key
  of the member's type at the top of the entity is.

Not measured: a path through a complex collection (`Items[].Sku`), a JSON-mapped complex type, and a foreign key to
such a key.
