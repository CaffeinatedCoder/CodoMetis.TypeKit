using Metalama.Framework.Aspects;
using Metalama.Framework.Code;
using Metalama.Framework.Fabrics;

namespace Spike.Generators;

internal sealed class Fabric : TransitiveProjectFabric
{
    public override void AmendProject(IProjectAmender amender) =>
        amender.SelectTypes(includeNestedTypes: true)
               .Where(type => type.TypeKind == TypeKind.Class
                           && type.AllImplementedInterfaces.Any(i => i.IsGeneric && i.Definition.Equals(TypeFactory.GetType(typeof(INamedSet<>)))))
               .AddAspect(_ => new NameAspect());
}
