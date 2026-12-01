using System.Diagnostics.CodeAnalysis;
using CodoMetis.TypeKit.ValueObjects;
using Metalama.Framework.Advising;
using Metalama.Framework.Aspects;
using Metalama.Framework.Code;
using static CodoMetis.TypeKit.Generators.AspectDiagnostics;

namespace CodoMetis.TypeKit.Generators;

/// <summary>
/// The first aspect on every value object: checks the declaration, introduces the field, the private
/// constructor, the explicit materializer and the entry-point helpers, and adds the other aspects.
/// </summary>
internal sealed partial class ValueObjectAspect : TypeAspect
{
    private readonly string? _companionClassNameOwner;
    private readonly string? _wrappedValueObjectRefusal;

    /// <param name="companionClassNameOwner">
    /// What already owns the name of the companion class, as <see cref="CompanionClass.NameOwner"/>
    /// answered it in the fabric, or <see langword="null"/> when the name is free.
    /// </param>
    /// <param name="wrappedValueObjectRefusal">
    /// Why the value object cannot wrap what it wraps, as
    /// <see cref="ValueObjectTypes.WrappedValueObjectRefusal"/> answered it in the fabric, or
    /// <see langword="null"/> when what it wraps is not a value object.
    /// </param>
    public ValueObjectAspect(string? companionClassNameOwner, string? wrappedValueObjectRefusal)
    {
        _companionClassNameOwner   = companionClassNameOwner;
        _wrappedValueObjectRefusal = wrappedValueObjectRefusal;
    }

    public override void BuildAspect(IAspectBuilder<INamedType> builder)
    {
        if (!TryResolve(builder, _wrappedValueObjectRefusal, out var kind, out var valueType))
        {
            builder.SkipAspect();
            return;
        }

        var target = builder.Target;

        if (!target.IsPartial)
            builder.Diagnostics.Report(MissingPartialKeyword.WithArguments(target));

        if (!target.IsRecord)
            builder.Diagnostics.Report(MissingRecordKeyword.WithArguments(target));

        if (target is { TypeKind: TypeKind.Struct, IsReadOnly: false })
            builder.Diagnostics.Report(MissingReadonlyKeyword.WithArguments(target));

        HideDefaultStructConstructor(builder);

        var marker = ValueObjectTypes.Markers(target)[0];

        var valueField = builder.IntroduceField(
            nameof(_value), IntroductionScope.Instance, OverrideStrategy.Fail,
            field =>
            {
                field.Type = valueType;
                GeneratedMembers.ValueField(target, valueType).Mark(field);
            }
        );

        var privateConstructor = builder.IntroduceConstructor(
            nameof(PrivateConstructor),
            buildConstructor: constructor =>
            {
                constructor.Accessibility      = Accessibility.Private;
                constructor.InitializerKind    = ConstructorInitializerKind.None;
                constructor.Parameters[0].Type = valueType;
                constructor.AddAttribute(CodeAnnotations.CompilerGenerated);
                constructor.AddAttribute(CodeAnnotations.GeneratedMember(GeneratedMembers.Construction(target, valueType, marker), GeneratedMembers.ConstructionMember(marker)));
                constructor.AddAttribute(CodeAnnotations.DebuggerStepThrough);
            },
            args: new { valueField = valueField.Declaration }
        );

        ImplementMaterializer(builder, valueType, privateConstructor.Declaration);

        var entryPointArgs = new { constructor = privateConstructor.Declaration, target, kind };

        var fromJson    = IntroduceEntryPoint(builder, nameof(FromJsonTemplate),    GeneratedMembers.FromJson(target, valueType, marker),    valueType, entryPointArgs);
        var fromText    = IntroduceEntryPoint(builder, nameof(FromTextTemplate),    GeneratedMembers.FromText(target, valueType, marker),    valueType, entryPointArgs);
        var tryFromText = IntroduceEntryPoint(builder, nameof(TryFromTextTemplate), GeneratedMembers.TryFromText(target, valueType, marker), valueType, entryPointArgs);

        builder.AspectState = new ValueObjectAspectState(
            kind,
            valueType.ToDurableRef(),
            privateConstructor.Declaration.ToDurableRef(),
            fromJson.ToDurableRef(),
            fromText.ToDurableRef(),
            tryFromText.ToDurableRef(),
            CompanionClass.Name(target),
            _companionClassNameOwner,
            ValueObjectDeclaration.DeclaresToString(target)
        );

        builder.Outbound.AddAspect<ValueObjectContractAspect>();
        builder.Outbound.AddAspect<ValueObjectJsonAspect>();
        builder.Outbound.AddAspect<ValueObjectParsableAspect>();
        builder.Outbound.AddAspect<ValueObjectFormattableAspect>();
        builder.Outbound.AddAspect<ValueObjectComparableAspect>();
        builder.Outbound.AddAspect<ValueObjectMinMaxValueAspect>();
        builder.Outbound.AddAspect<ValueObjectArithmeticAspect>();
        builder.Outbound.AddAspect<ValueObjectTypeConverterAspect>();
        builder.Outbound.AddAspect<ValueObjectConvertibleAspect>();
        builder.Outbound.AddAspect<ValueObjectCompanionAspect>();
    }

    /// <summary>
    /// The one marker, the kind and the wrapped type, or an error for a declaration that cannot be
    /// generated. Generating it anyway would fail later with a far less useful message.
    /// </summary>
    private static bool TryResolve(IAspectBuilder<INamedType> builder, string? wrappedValueObjectRefusal, out ValueObjectKind kind, [NotNullWhen(true)] out INamedType? valueType)
    {
        var target  = builder.Target;
        var markers = ValueObjectTypes.Markers(target);

        kind      = default;
        valueType = null;

        // A C# 15 union is a struct that C# gives a Value of its own and that may hold no instance field, so the
        // aspect has nowhere to keep the wrapped value: it was told to be partial, a record and readonly, which no
        // union can be, and then failed introducing the field (LAMA0555) and crashed (LAMA0041). The attribute form,
        // a struct or class with [Union], is a union too (IsUnion), and its Value is the language's.
        if (target.IsUnion)
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target,
                "it is a union, which has a Value of its own, the case it holds, and no field to keep a wrapped value in; declare a readonly partial record struct that wraps the union, or make the value object one of the union's cases")));
            return false;
        }

        if (markers.Count != 1)
        {
            builder.Diagnostics.Report(MoreThanOneMarker.WithArguments((target, string.Join(", ", markers.Select(marker => marker.ToDisplayString())))));
            return false;
        }

        var marker = markers[0];
        kind = ValueObjectTypes.KindOf(marker);

        if (kind == ValueObjectKind.Validated && !marker.TypeArguments[0].Equals(target))
        {
            builder.Diagnostics.Report(MarkerNamesAnotherType.WithArguments((target, marker)));
            return false;
        }

        if (target.IsGeneric || target.DeclaringType is { IsGeneric: true })
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, "a value object cannot be generic or nested in a generic type")));
            return false;
        }

        // A member cannot have its type's name (CS0542, inside the generated code, as LAMA0611): Value,
        // and every other member the generators introduce into a value object of some wrapped type.
        if (target.Name == nameof(IValueObject<,>.Value))
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, $"a value object cannot be named '{nameof(IValueObject<,>.Value)}', the name of its generated property; rename it")));
            return false;
        }

        if (GeneratedMembers.NamesInAnyValueObject(target, marker).Contains(target.Name))
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, $"a value object cannot be named '{target.Name}', the name of a member the generators introduce, since a member cannot have the name of its type; rename it")));
            return false;
        }

        // The companion class and the attribute's type arguments sit outside the file, where a file-local
        // type, or one nested in it, cannot be named, and Metalama crashed on it (LAMA0001, naming nothing).
        if (ValueObjectDeclaration.IsFileLocal(target))
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, "a value object cannot be file-local or nested in a file-local type, since generated code outside its file refers to it; declare it, and any type it is nested in, internal instead")));
            return false;
        }

        // A record class that can be derived from is not generated: a derived record compares equal
        // only to its own type, which is not value equality, and a derived value object then failed
        // inside the generated code (LAMA0611), where the error names nothing the user wrote.
        if (target is { TypeKind: TypeKind.Class, IsSealed: false })
        {
            builder.Diagnostics.Report(MissingSealedKeyword.WithArguments(target));
            return false;
        }

        for (var baseType = target.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (!baseType.IsAbstract && ValueObjectTypes.Markers(baseType).Count > 0)
            {
                builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, $"it derives from '{baseType.ToDisplayString()}', which is a value object itself")));
                return false;
            }
        }

        // Metalama writes its override of the record's synthesized ToString() into every part of the
        // declaration, and the second copy failed inside the generated code (LAMA0611, CS0111). Only the
        // user's own parts count: Sources leaves out a part a source generator added ([GeneratedRegex]),
        // which Metalama does not write into, and such a value object builds.
        if (target.Sources.Length > 1)
        {
            builder.Diagnostics.Report(DeclaredInSeveralParts.WithArguments((target, target.Sources.Length)));
            return false;
        }

        // Before the private constructor is introduced. One with its signature failed inside the
        // generated code (LAMA0611), and a positional record failed the aspect (LAMA0500, or LAMA0041
        // where it threw). Any other compiled, and either skipped Create or left the field unassigned:
        // a Value of null, or of a string Create refuses. A hand-written copy constructor did the same
        // to `with`.
        // The compiler's implicit constructors are the struct's parameterless one and the record
        // class's copy constructor; a static constructor is not in this list and stays allowed.
        var declaredConstructors = target.Constructors.Where(constructor => !constructor.IsImplicitlyDeclared).ToList();

        if (declaredConstructors.Count > 0)
        {
            builder.Diagnostics.Report(HandWrittenConstructor.WithArguments((target, DescribeConstructors(target, declaredConstructors))));
            return false;
        }

        if (ValueObjectTypes.WrappedType(marker) is not INamedType namedValueType)
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, $"the wrapped type '{ValueObjectTypes.WrappedType(marker).ToDisplayString()}' is not a class, struct or enum")));
            return false;
        }

        // The markers' notnull constraint is only a warning (CS8714), so IValue<int?> reaches here,
        // and the generated JSON converter and parsing then fail to compile, which Metalama reports
        // as a bug in an aspect (LAMA0611/0612). Absence belongs to the value object, not to what
        // it wraps: an optional OrderId is an OrderId?, not an OrderId over a Guid?.
        if (namedValueType.IsNullable == true)
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target,
                $"the wrapped type '{namedValueType.ToDisplayString()}' is nullable; wrap '{namedValueType.ToNonNullable().ToDisplayString()}' and declare the property or parameter as '{target.Name}?' where the value can be absent")));
            return false;
        }

        // object holds a value of any type, and the serializer writes an object by the type of what it
        // holds, which a converter called directly does not: OverObject.From(5) was written as {} where an
        // object property holding 5 is written as 5 (measured 2026-10-13). An interface or an abstract
        // class is written and read as the serializer writes it (its declared members, or polymorphic
        // where the type says so), so it stays allowed.
        if (namedValueType.SpecialType == SpecialType.Object)
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target,
                "the wrapped type 'object' holds a value of any type, which the serializer writes by its run-time type and a value object's converter cannot (5 was written as {}); wrap the type the value has")));
            return false;
        }

        // System.Enum is the base of every enum and no enum itself: its generic Enum.Parse<TEnum>(string)
        // was taken for a Parse of its own, and the generated parsing failed inside the generated code
        // (LAMA0611, CS0411), naming nothing the user wrote.
        if (namedValueType.Equals(TypeFactory.GetNamedType(typeof(Enum))))
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target,
                "the wrapped type 'Enum' is the base of every enum and no enum itself; wrap the enum type")));
            return false;
        }

        // A generic wrapped type, tuples included, failed inside the generated code (LAMA0611): its
        // name lost its type arguments there, and a named tuple broke the attribute. Refused rather than
        // made to work, because a value object's equality is its wrapped value's, and a generic type's
        // is not value equality in general. Refusing now and lifting it later breaks nobody.
        if (namedValueType.IsGeneric || IsNestedInGeneric(namedValueType))
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target,
                $"the wrapped type '{namedValueType.ToDisplayString()}' is generic, and a value object's equality is its wrapped value's, which a generic type does not guarantee (a List<T> compares by reference); wrap a non-generic type of your own that has the equality you need")));
            return false;
        }

        // Before the field is introduced: over a struct that wraps itself it has no layout (CS0523),
        // which Metalama reports as a bug in this aspect.
        if (wrappedValueObjectRefusal is not null)
        {
            builder.Diagnostics.Report(UnsupportedValueObject.WithArguments((target, wrappedValueObjectRefusal)));
            return false;
        }

        // Before anything is introduced, as for the constructors above: a hand-written member the
        // generators introduce themselves failed the aspect (LAMA0500, LAMA0512, LAMA0521, LAMA0531) or
        // the generated code (LAMA0611), naming no fix, or was kept silently as a Parse or a format the
        // rest of the generated code never agreed to.
        var declaredByHand = ValueObjectDeclaration.GeneratedMembersDeclaredByHand(target, namedValueType, kind);

        if (declaredByHand.Count > 0)
        {
            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments((target, string.Join(", ", declaredByHand),
                (declaredByHand.Count == 1 ? "the generators introduce it themselves; remove it" : "the generators introduce these themselves; remove them")
              + ". The generated members a value object may declare instead are "
              + (kind == ValueObjectKind.Validated ? "TryFrom, FromKnownGood, Revalidate, " : "")
              + $"CompareTo({target.Name}) and ToString()")));
            return false;
        }

        // A seam is kept where the value object declares it. A base record's stood in for the generated member
        // without a word, so it is refused, naming what to declare instead (#194).
        var inheritedSeams = ValueObjectDeclaration.InheritedSeams(target, namedValueType, kind);

        if (inheritedSeams.Count > 0)
        {
            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments((target, string.Join(", ", inheritedSeams),
                $"a seam is kept only where the value object declares it, and a base record's would stand in for the generated member without a word; declare it on {target.Name} itself, calling the base's if that is what you mean, or remove it from the base")));
            return false;
        }

        // The generated code calls {TSelf}.Create(value), which cannot reach an explicit implementation
        // (LAMA0611, CS1929). Refused rather than called through a constrained type parameter: the
        // smaller change, and a public Create is what IValidatedValue documents. Beside a public one, an
        // explicit one is a second rule set: generic code calling T.Create reached it, and every
        // generated entry point the public one. One Create, public, implements the interface too.
        // A base record's or an interface's counts (#195). The value object cannot remove it, and declaring the
        // marker itself makes its own Create the one that implements it.
        var createDeclaration = "";
        var createInherited   = false;
        var (createExplicitly, createCallable) = kind == ValueObjectKind.Validated ? ValueObjectDeclaration.CreateDeclarations(target, marker, out createDeclaration, out createInherited) : (false, false);

        if (createExplicitly)
        {
            var signature = $"'public static Result<{target.Name}, {marker.TypeArguments[2].ToDisplayString()}> Create({namedValueType.ToDisplayString()} value)'";

            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments(createCallable
                ? (target,
                   $"Create both as a static method and as {createDeclaration}",
                   createInherited
                       ? $"every generated way in calls {target.Name}.Create and generic code calling T.Create reaches the inherited one, so it would have two rule sets; declare {marker.ToDisplayString()} on {target.Name} itself, so that its own Create implements it"
                       : $"every generated way in calls {target.Name}.Create and generic code calling T.Create reaches the explicit one, so it would have two rule sets; remove the explicit implementation and keep one Create, {signature}, which implements the interface too")
                : (target,
                   $"Create only as {createDeclaration}",
                   createInherited
                       ? $"the generated code calls {target.Name}.Create, which cannot reach an explicit implementation; declare it as {signature}, and {marker.ToDisplayString()} on {target.Name} itself, so that it implements it"
                       : $"the generated code calls {target.Name}.Create, which cannot reach an explicit implementation; declare it as {signature}")));
            return false;
        }

        // A base record's ToString() that is not sealed was replaced by the generated one without a word,
        // and what it hid was printed. A sealed one is the seam (DeclaresToString): C# keeps it in every
        // derived record. Refused rather than honoured here, since C# replaces an unsealed one too, with
        // the derived record's synthesized ToString(): it was never what the value object printed.
        if (ValueObjectDeclaration.UnsealedInheritedToString(target) is { } inheritedToString)
        {
            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments((target,
                $"{inheritedToString.ToDisplayString()} in its base type, which is not sealed",
                $"its generated ToString() replaces it and prints the wrapped value, as a record's synthesized one would; declare ToString() in {target.Name} (it may return base.ToString()), "
              + $"or seal the base's, which C# keeps in every derived record and the generators then keep too")));
            return false;
        }

        // The record's synthesized ToString() calls PrintMembers; the generated one replaces it and does
        // not, so what a hand-written PrintMembers hid was printed, the sibling of the ToString() leak
        // the seam fixed. Refused rather than made a second seam: ToString() already is one, and says
        // what it prints in one place rather than as "Pin { *** }".
        var printMembers = ValueObjectDeclaration.PrintMembersDeclaredByHand(target);

        if (printMembers.Count > 0)
        {
            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments((target, string.Join(", ", printMembers),
                "its ToString() is generated, prints the wrapped value and never calls PrintMembers, so what PrintMembers leaves out would be printed; "
              + "to change what it prints, declare ToString() instead, which is kept")));
            return false;
        }

        // A hand-written equality was kept by the record while the generated ordering, the JSON keys and
        // the column went on comparing the wrapped value, so values it called equal sorted apart.
        // Refused rather than made a seam: normalising in Create makes equal values hold the same wrapped
        // value, which every one of those agrees with, while a hand-written CompareTo beside it would
        // align the ordering alone.
        var equality = ValueObjectDeclaration.EqualityDeclaredByHand(target);

        if (equality.Count > 0)
        {
            builder.Diagnostics.Report(HandWrittenGeneratedMember.WithArguments((target, string.Join(", ", equality),
                "a value object's equality is its wrapped value's, as its ordering, its JSON and its EF Core column are, and a hand-written one disagrees with them: "
              + "values it calls equal sort apart, and a HashSet and a SortedSet of the same values differ in size. To make values that differ only in form equal, normalise them in Create"
              + (kind == ValueObjectKind.Plain ? $" (declare {target.Name} as IValidatedValue to get one)" : "")
              + ", so that equal values hold the same wrapped value")));
            return false;
        }

        // A base record's equality, which the derived record's synthesized one called: over a base record
        // the equality is generated, the wrapped value's, and no longer calls it. A Warning, and the value
        // object is generated, since an Error that reports more waits for a major version.
        var inheritedEquality = ValueObjectDeclaration.InheritedEquality(target);

        if (inheritedEquality.Count > 0)
            builder.Diagnostics.Report(InheritedEqualityNotUsed.WithArguments((target, string.Join(", ", inheritedEquality))));

        // Before the field is introduced, so what is found is the user's. JSON, parsing and the
        // materializer carried the wrapped value alone, while the record's equality compared the rest:
        // lost on a round trip, and a lazily filled cache made equal instances unequal. A required
        // member failed inside the generated code (LAMA0611, CS9035).
        var state = ValueObjectDeclaration.InstanceStateBesideTheValue(target);

        if (state.Count > 0)
        {
            builder.Diagnostics.Report(StateBesideTheWrappedValue.WithArguments((target, string.Join(", ", state))));
            return false;
        }

        valueType = namedValueType;
        return true;
    }

    private static bool IsNestedInGeneric(INamedType type)
    {
        for (var container = type.DeclaringType; container is not null; container = container.DeclaringType)
        {
            if (container.IsGeneric) return true;
        }

        return false;
    }

    /// <summary>
    /// What CMTK1009 names: a positional record's parameter list as it is written, any other
    /// constructor by its signature.
    /// </summary>
    private static string DescribeConstructors(INamedType target, IReadOnlyList<IConstructor> constructors) =>
        string.Join(", ", constructors.Select(constructor =>
            constructor.Equals(target.PrimaryConstructor)
                ? $"the parameter list ({string.Join(", ", constructor.Parameters.Select(parameter => $"{parameter.Type.ToDisplayString()} {parameter.Name}"))})"
                : $"the constructor {constructor.ToDisplayString()}"));

    private static void HideDefaultStructConstructor(IAspectBuilder<INamedType> builder)
    {
        if (builder.Target.TypeKind != TypeKind.Struct) return;

        var constructor = builder.Target.Constructors.Single(c => c is { Accessibility: Accessibility.Public, Parameters.Count: 0 });
        builder.With(constructor).IntroduceAttribute(CodeAnnotations.DebuggerHidden);
        builder.With(constructor).IntroduceAttribute(CodeAnnotations.EditorNonBrowsable);
        builder.With(constructor).IntroduceAttribute(CodeAnnotations.DebuggerStepThrough);
    }

    /// <summary>
    /// <c>IValueObjectMaterializer&lt;TSelf, T&gt;</c>, implemented explicitly so the validation-free
    /// path is not on the type's public surface and can only be reached through a type parameter
    /// constrained to the interface.
    /// </summary>
    private static void ImplementMaterializer(IAspectBuilder<INamedType> builder, INamedType valueType, IConstructor privateConstructor)
    {
        var contract     = TypeFactory.GetNamedType(typeof(IValueObjectMaterializer<,>)).MakeGenericInstance(builder.Target, valueType);
        var materializer = builder.ImplementInterface(contract);

        materializer.ExplicitMembers.IntroduceMethod(
            nameof(MaterializeTemplate),
            IntroductionScope.Static,
            OverrideStrategy.Fail,
            method =>
            {
                method.Name               = nameof(IValueObjectMaterializer<,>.Materialize);
                method.ReturnType         = builder.Target;
                method.Parameters[0].Type = valueType;
                method.AddAttribute(CodeAnnotations.CompilerGenerated);
                method.AddAttribute(CodeAnnotations.GeneratedMember(contract, nameof(IValueObjectMaterializer<,>.Materialize)));
            },
            args: new { constructor = privateConstructor }
        );
    }

    private static IMethod IntroduceEntryPoint(IAspectBuilder<INamedType> builder, string template, GeneratedMember entryPoint, INamedType valueType, object args) =>
        builder.IntroduceMethod(
            template,
            IntroductionScope.Static,
            OverrideStrategy.Fail,
            method =>
            {
                method.Accessibility      = Accessibility.Private;
                method.Parameters[0].Type = valueType;

                if (method.Parameters.Any(parameter => parameter.Name == "result"))
                    method.Parameters["result"].Type = builder.Target;
                else
                    method.ReturnType = builder.Target;

                method.AddAttribute(CodeAnnotations.EditorNonBrowsable);
                method.AddAttribute(CodeAnnotations.DebuggerStepThrough);
                entryPoint.Mark(method);
            },
            args: args
        ).Declaration;
}
