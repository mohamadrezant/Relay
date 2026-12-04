using System.Collections;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using Relay.Mapper.Contracts;

namespace Relay.Mapper.Abstractions;

/// <summary>
/// Provides a reflection-based implementation of <see cref="IMapper"/> that resolves
/// mapping profiles at runtime based on source and destination types.
/// </summary>
/// <remarks>
/// This mapper supports mapping single objects and collections, as well as projecting
/// <see cref="IQueryable"/> instances using mapping expressions.
///
/// Mapping expressions are compiled once per source and destination pair and the
/// compiled delegates are reused by subsequent mappings.
/// </remarks>
public abstract class ReflectionBasedMapper : IMapper
{
    private static readonly Type NoElementType = typeof(void);

    private readonly ConcurrentDictionary<(Type Source, Type Destination), Func<object, object>> _compiledProfiles = [];
    private readonly ConcurrentDictionary<(Type Source, Type Destination, Type Target, Type ListOrArraySourceType), Func<IEnumerable, object>> _collectionMappers = [];
    private readonly ConcurrentDictionary<Type, Type> _enumerableElementTypes = [];

    /// <summary>
    /// Maps a source object to the specified destination type.
    /// </summary>
    /// <typeparam name="TDestination">The destination type.</typeparam>
    /// <param name="source">The source object to map.</param>
    /// <returns>The mapped destination object, or <see langword="null"/> when the source is null.</returns>
    public TDestination Map<TDestination>(object source)
        where TDestination : class
    {
        if (source is null)
            return default;

        // fast path: a compiled profile already exists for this runtime source type and destination,
        // so a repeated mapping needs one cache lookup instead of profile resolution
        var sourceType = source.GetType();

        if (_compiledProfiles.TryGetValue((sourceType, typeof(TDestination)), out var mapItem))
            return mapItem(source) as TDestination;

        if (source is IEnumerable enumerable && source is not string)
        {
            if (IsCollectionType(typeof(TDestination)))
                return MapCollection<TDestination>(enumerable);

            var firstItem = GetFirstItem(enumerable);

            if (firstItem is null)
                return default;

            return MapSingle<TDestination>(firstItem);
        }

        return MapSingle<TDestination>(source);
    }

    /// <summary>
    /// Maps a single source object to the specified destination type using its mapping profile.
    /// </summary>
    /// <typeparam name="TDestination">The destination type.</typeparam>
    /// <param name="source">The source object to map.</param>
    /// <returns>The mapped destination object.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the mapping profile, mapping expression, or compiled mapping delegate cannot be resolved.
    /// </exception>
    private TDestination MapSingle<TDestination>(object source)
        where TDestination : class
    {
        if (source is null)
            return default;

        var sourceType = source.GetType();
        var profile = FindMappingProfile<TDestination>(sourceType);

        if (profile?.Expression is null)
        {
            throw new InvalidOperationException($"Mapping profile or expression is null for {sourceType.Name} -> {typeof(TDestination).Name}");
        }

        var mapItem = GetCompiledProfile(sourceType, typeof(TDestination), profile.Expression);

        return mapItem(source) as TDestination;
    }

    /// <summary>
    /// Maps all elements of a source collection to the specified destination collection type.
    /// </summary>
    /// <typeparam name="TDestination">The destination collection type.</typeparam>
    /// <param name="sourceCollection">The source collection to map.</param>
    /// <returns>The mapped destination collection, or <see langword="null"/> when the source collection is null.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the destination element type or mapping profile cannot be determined,
    /// or when the mapping expression cannot be compiled.
    /// </exception>
    private TDestination MapCollection<TDestination>(IEnumerable sourceCollection)
        where TDestination : class
    {
        if (sourceCollection is null)
            return default;

        var destinationType = typeof(TDestination);

        var destinationElementType = GetEnumerableElementType(destinationType)
            ?? throw new InvalidOperationException($"Cannot determine element type of {destinationType.Name}");

        var sourceElementType = GetCollectionElementType(sourceCollection);

        var profile = FindMappingProfile(sourceElementType, destinationElementType);

        if (profile?.Expression is null)
        {
            throw new InvalidOperationException($"Mapping profile not found for {sourceElementType.Name} -> {destinationElementType.Name}");
        }

        // legacy non-generic IEnumerable target keeps the object-list path
        if (destinationType == typeof(IEnumerable))
        {
            var mapItem = GetCompiledProfile(sourceElementType, destinationElementType, profile.Expression);

            var resultList = new List<object>();

            foreach (var item in sourceCollection)
            {
                resultList.Add(mapItem(item));
            }

            return resultList as TDestination;
        }

        // non-generic, non-array targets keep the pass-through behavior
        if (!destinationType.IsGenericType && !destinationType.IsArray)
            return sourceCollection as TDestination;

        // sources that are exactly List<TSource> or TSource[] get a dedicated loop without a boxed enumerator
        var listOrArraySourceType = GetListOrArraySourceType(sourceCollection.GetType(), sourceElementType);

        var mapper = _collectionMappers.GetOrAdd(
            (sourceElementType, destinationElementType, destinationType, listOrArraySourceType),
            static (key, expression) => BuildCollectionMapper(key.Source, key.Destination, key.Target, key.ListOrArraySourceType, (LambdaExpression)expression),
            profile.Expression);

        return mapper(sourceCollection) as TDestination;
    }

    /// <summary>
    /// Builds a compiled, strongly typed collection mapper that iterates the source sequence,
    /// applies the mapping profile inline, and populates the destination collection without
    /// per-item boxing. Sources that do not implement the typed enumerable interface fall
    /// back to the boxed per-item path inside the same compiled delegate.
    /// </summary>
    /// <param name="sourceElementType">The runtime element type of the source collection.</param>
    /// <param name="destinationElementType">The element type of the destination collection.</param>
    /// <param name="targetType">The requested destination collection type.</param>
    /// <param name="listOrArraySourceType">The runtime source type when it is exactly a <see cref="List{T}"/> or an array of the source element type; otherwise <see langword="null"/>.</param>
    /// <param name="profile">The mapping profile expression to apply to each item.</param>
    /// <returns>A compiled delegate that maps a source sequence to the destination collection.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the requested collection type is not supported.
    /// </exception>
    private static Func<IEnumerable, object> BuildCollectionMapper(Type sourceElementType, Type destinationElementType, Type targetType, Type listOrArraySourceType, LambdaExpression profile)
    {
        Type collectionType;
        bool materializeToArray = false;

        if (targetType.IsArray)
        {
            collectionType = typeof(List<>).MakeGenericType(destinationElementType);
            materializeToArray = true;
        }
        else
        {
            var genericDefinition = targetType.GetGenericTypeDefinition();

            if (genericDefinition == typeof(IEnumerable<>) ||
                genericDefinition == typeof(ICollection<>) ||
                genericDefinition == typeof(IReadOnlyCollection<>) ||
                genericDefinition == typeof(IReadOnlyList<>) ||
                genericDefinition == typeof(List<>))
            {
                collectionType = typeof(List<>).MakeGenericType(destinationElementType);
            }
            else if (genericDefinition == typeof(HashSet<>))
            {
                collectionType = typeof(HashSet<>).MakeGenericType(destinationElementType);
            }
            else
            {
                throw new InvalidOperationException($"Collection type '{targetType.Name}' is not supported.");
            }
        }

        var addMethod = collectionType.GetMethod("Add", [destinationElementType])
            ?? throw new InvalidOperationException($"Add method not found on {collectionType.Name}");

        var toArrayMethod = materializeToArray
            ? collectionType.GetMethod("ToArray")
            : null;

        var moveNextMethod = typeof(IEnumerator).GetMethod(nameof(IEnumerator.MoveNext))!;
        var typedGetEnumeratorMethod = typeof(IEnumerable<>).MakeGenericType(sourceElementType).GetMethod(nameof(IEnumerable.GetEnumerator))!;
        var objectGetEnumeratorMethod = typeof(IEnumerable).GetMethod(nameof(IEnumerable.GetEnumerator))!;
        var disposeMethod = typeof(IDisposable).GetMethod(nameof(IDisposable.Dispose))!;

        var source = Expression.Parameter(typeof(IEnumerable), "source");
        var collection = Expression.Variable(collectionType, "collection");

        var typedSource = Expression.Convert(source, typeof(IEnumerable<>).MakeGenericType(sourceElementType));
        var typedEnumerator = Expression.Variable(typeof(IEnumerator<>).MakeGenericType(sourceElementType), "enumerator");
        var typedItem = Expression.Variable(sourceElementType, "item");

        if (listOrArraySourceType is not null)
        {
            return BuildListOrArrayMapper(
                source,
                collection,
                sourceElementType,
                listOrArraySourceType,
                addMethod,
                toArrayMethod,
                profile);
        }

        var typedBreak = Expression.Label("break");
        var typedLoop = Expression.Loop(
            Expression.IfThenElse(
                Expression.Call(typedEnumerator, moveNextMethod),
                Expression.Block(
                    Expression.Assign(typedItem, Expression.Property(typedEnumerator, nameof(IEnumerator<>.Current))),
                    Expression.Call(collection, addMethod, Expression.Invoke(profile, typedItem))),
                Expression.Break(typedBreak)),
            typedBreak);

        // sources that do not implement IEnumerable<TSource> keep working through the boxed profile
        var boxedMapItem = Expression.Constant(CompileProfile(sourceElementType, profile));
        var boxedEnumerator = Expression.Variable(typeof(IEnumerator), "enumerator");
        var boxedItem = Expression.Variable(typeof(object), "item");

        var boxedBreak = Expression.Label("break");
        var boxedLoop = Expression.Loop(
            Expression.IfThenElse(
                Expression.Call(boxedEnumerator, moveNextMethod),
                Expression.Block(
                    Expression.Assign(boxedItem, Expression.Property(boxedEnumerator, nameof(IEnumerator.Current))),
                    Expression.Call(collection, addMethod, Expression.Convert(Expression.Invoke(boxedMapItem, boxedItem), destinationElementType))),
                Expression.Break(boxedBreak)),
            boxedBreak);

        var body = Expression.Block(
            [collection],
            Expression.Assign(collection, BuildCollectionConstruction(collectionType, source)),
            Expression.IfThenElse(
                Expression.TypeIs(source, typedSource.Type),
                Expression.Block(
                    [typedEnumerator, typedItem],
                    Expression.Assign(typedEnumerator, Expression.Call(typedSource, typedGetEnumeratorMethod)),
                    Expression.TryFinally(typedLoop, Expression.Call(typedEnumerator, disposeMethod))),
                Expression.Block(
                    [boxedEnumerator, boxedItem],
                    Expression.Assign(boxedEnumerator, Expression.Call(source, objectGetEnumeratorMethod)),
                    Expression.TryFinally(boxedLoop, Expression.IfThen(
                        Expression.TypeIs(boxedEnumerator, typeof(IDisposable)),
                        Expression.Call(Expression.Convert(boxedEnumerator, typeof(IDisposable)), disposeMethod))))),
            materializeToArray
                ? Expression.Convert(Expression.Call(collection, toArrayMethod!), typeof(object))
                : Expression.Convert(collection, typeof(object)));

        return Expression
            .Lambda<Func<IEnumerable, object>>(body, source)
            .Compile();
    }

    /// <summary>
    /// Returns the runtime source type when it is exactly a <see cref="List{T}"/> or an array whose element
    /// type is the source element type, so the collection mapper can use a dedicated loop for it.
    /// </summary>
    /// <param name="runtimeSourceType">The runtime type of the source collection.</param>
    /// <param name="sourceElementType">The element type of the source collection.</param>
    /// <returns>The runtime source type, or <see langword="null"/> when no dedicated loop applies.</returns>
    private static Type GetListOrArraySourceType(Type runtimeSourceType, Type sourceElementType)
    {
        if (runtimeSourceType.IsGenericType &&
            runtimeSourceType.GetGenericTypeDefinition() == typeof(List<>) &&
            runtimeSourceType.GetGenericArguments()[0] == sourceElementType)
        {
            return runtimeSourceType;
        }

        if (runtimeSourceType.IsArray && runtimeSourceType.GetElementType() == sourceElementType)
            return runtimeSourceType;

        return null;
    }

    /// <summary>
    /// Builds the compiled mapper for a source that is exactly a <see cref="List{T}"/> or an array. It iterates
    /// with the concrete enumerator or index, so no enumerator is boxed, and pre-sizes lists by the source count.
    /// </summary>
    /// <param name="source">The source sequence parameter.</param>
    /// <param name="collection">The destination collection variable.</param>
    /// <param name="sourceElementType">The element type of the source collection.</param>
    /// <param name="listOrArraySourceType">The exact runtime type of the source.</param>
    /// <param name="addMethod">The typed <c>Add</c> method of the destination collection.</param>
    /// <param name="toArrayMethod">The method converting the destination list to an array, or <see langword="null"/> for non-array targets.</param>
    /// <param name="profile">The mapping profile expression to apply to each item.</param>
    /// <returns>A compiled delegate that maps the source to the destination collection.</returns>
    private static Func<IEnumerable, object> BuildListOrArrayMapper(
        ParameterExpression source,
        ParameterExpression collection,
        Type sourceElementType,
        Type listOrArraySourceType,
        MethodInfo addMethod,
        MethodInfo toArrayMethod,
        LambdaExpression profile)
    {
        var collectionType = collection.Type;

        // the inner block owns the concrete source and the loop variables; the outer block creates the
        // destination first so lists can be pre-sized from the source count
        var concreteSource = Expression.Variable(listOrArraySourceType, "concreteSource");
        var item = Expression.Variable(sourceElementType, "item");
        var breakLabel = Expression.Label("break");

        Expression capacity = listOrArraySourceType.IsArray
            ? Expression.ArrayLength(concreteSource)
            : Expression.Property(concreteSource, nameof(List<object>.Count));

        Expression newCollection = collectionType.GetGenericTypeDefinition() == typeof(List<>)
            ? Expression.New(collectionType.GetConstructor([typeof(int)])!, capacity)
            : Expression.New(collectionType.GetConstructor(Type.EmptyTypes)!);

        var result = toArrayMethod is null
            ? Expression.Convert(collection, typeof(object))
            : Expression.Convert(Expression.Call(collection, toArrayMethod), typeof(object));

        var addTo = Expression.Call(collection, addMethod, Expression.Invoke(profile, item));

        Expression loop;

        if (listOrArraySourceType.IsArray)
        {
            var index = Expression.Variable(typeof(int), "index");

            loop = Expression.Block(
                [index],
                Expression.Assign(index, Expression.Constant(0)),
                Expression.Loop(
                    Expression.IfThenElse(
                        Expression.LessThan(index, Expression.ArrayLength(concreteSource)),
                        Expression.Block(
                            Expression.Assign(item, Expression.ArrayIndex(concreteSource, index)),
                            addTo,
                            Expression.PostIncrementAssign(index)),
                        Expression.Break(breakLabel)),
                    breakLabel));
        }
        else
        {
            var enumeratorType = listOrArraySourceType.GetNestedType("Enumerator")?.MakeGenericType(sourceElementType)
                ?? throw new InvalidOperationException($"Enumerator not found on {listOrArraySourceType.Name}");

            var enumerator = Expression.Variable(enumeratorType, "enumerator");

            loop = Expression.Block(
                [enumerator],
                Expression.Assign(enumerator, Expression.Call(concreteSource, listOrArraySourceType.GetMethod(nameof(IEnumerable.GetEnumerator))!)),
                Expression.Loop(
                    Expression.IfThenElse(
                        Expression.Call(enumerator, enumeratorType.GetMethod(nameof(IEnumerator.MoveNext))!),
                        Expression.Block(
                            Expression.Assign(item, Expression.Property(enumerator, nameof(IEnumerator<>.Current))),
                            addTo),
                        Expression.Break(breakLabel)),
                    breakLabel));
        }

        var body = Expression.Block(
            [concreteSource, collection, item],
            Expression.Assign(concreteSource, Expression.Convert(source, listOrArraySourceType)),
            Expression.Assign(collection, newCollection),
            loop,
            result);

        return Expression
            .Lambda<Func<IEnumerable, object>>(body, source)
            .Compile();
    }

    /// <summary>
    /// Builds the collection construction expression, pre-sizing lists when the source exposes a count.
    /// </summary>
    /// <param name="collectionType">The concrete collection type to construct.</param>
    /// <param name="source">The source sequence parameter.</param>
    /// <returns>A new-expression that constructs the destination collection.</returns>
    private static NewExpression BuildCollectionConstruction(Type collectionType, ParameterExpression source)
    {
        var isList = collectionType.GetGenericTypeDefinition() == typeof(List<>);

        if (isList)
        {
            var capacity = Expression.Condition(
                Expression.TypeIs(source, typeof(ICollection)),
                Expression.Property(Expression.Convert(source, typeof(ICollection)), nameof(ICollection.Count)),
                Expression.Constant(0, typeof(int)));

            return Expression.New(collectionType.GetConstructor([typeof(int)])!, capacity);
        }

        return Expression.New(collectionType.GetConstructor(Type.EmptyTypes)!);
    }

    /// <summary>
    /// Returns a cached object-to-object wrapper of the mapping expression for the specified
    /// type pair, compiling it on first use.
    /// </summary>
    /// <param name="sourceType">The runtime source type.</param>
    /// <param name="destinationType">The destination type.</param>
    /// <param name="expression">The mapping expression of the resolved profile.</param>
    /// <returns>A delegate that maps a boxed source object to a boxed destination object.</returns>
    private Func<object, object> GetCompiledProfile(Type sourceType, Type destinationType, Expression expression)
        => _compiledProfiles.GetOrAdd(
            (sourceType, destinationType),
            static (key, expression) => CompileProfile(key.Source, expression),
            expression);

    /// <summary>
    /// Wraps the strongly typed mapping expression into an object-to-object delegate.
    /// </summary>
    /// <param name="sourceType">The runtime source type.</param>
    /// <param name="expression">The mapping expression to wrap.</param>
    /// <returns>A compiled delegate that maps a boxed source object to a boxed destination object.</returns>
    private static Func<object, object> CompileProfile(Type sourceType, Expression expression)
    {
        var compiledLambda = ((LambdaExpression)expression).Compile();

        var parameter = Expression.Parameter(typeof(object));

        return Expression
            .Lambda<Func<object, object>>(
                Expression.Convert(
                    Expression.Invoke(
                        Expression.Constant(compiledLambda),
                        Expression.Convert(parameter, sourceType)),
                    typeof(object)),
                parameter)
            .Compile();
    }

    /// <summary>
    /// Determines whether the specified type represents a supported collection type.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>
    /// <see langword="true"/> when the type represents an enumerable or array;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    private bool IsCollectionType(Type type)
    {
        if (type == typeof(IEnumerable))
            return true;

        if (type.IsArray)
            return true;

        return GetEnumerableElementType(type) is not null;
    }

    /// <summary>
    /// Determines the element type of a runtime collection.
    /// </summary>
    /// <param name="collection">The collection to inspect.</param>
    /// <returns>
    /// The collection element type, or <see cref="object"/> when the element type cannot be determined.
    /// </returns>
    private Type GetCollectionElementType(IEnumerable collection)
    {
        var collectionType = collection.GetType();

        var elementType = GetEnumerableElementType(collectionType);

        if (elementType is not null)
            return elementType;

        foreach (var item in collection)
        {
            if (item is not null)
                return item.GetType();
        }

        return typeof(object);
    }

    /// <summary>
    /// Retrieves the first item from an enumerable sequence.
    /// </summary>
    /// <param name="enumerable">The sequence to inspect.</param>
    /// <returns>The first item in the sequence, or <see langword="null"/> when the sequence is empty.</returns>
    private static object GetFirstItem(IEnumerable enumerable)
    {
        foreach (var item in enumerable)
        {
            return item;
        }

        return default;
    }

    /// <summary>
    /// Determines the element type represented by the specified enumerable type.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>
    /// The enumerable element type, or <see langword="null"/> when the type does not represent a generic enumerable.
    /// </returns>
    /// <remarks>
    /// The element type is resolved once per type and cached, so repeated mappings do not
    /// enumerate the type's interfaces again.
    /// </remarks>
    private Type GetEnumerableElementType(Type type)
    {
        var elementType = _enumerableElementTypes.GetOrAdd(
            type,
            static runtimeType => ResolveEnumerableElementType(runtimeType) ?? NoElementType);

        return elementType == NoElementType ? null : elementType;
    }

    /// <summary>
    /// Determines the element type represented by the specified enumerable type.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>
    /// The enumerable element type, or <see langword="null"/> when the type does not represent a generic enumerable.
    /// </returns>
    private static Type ResolveEnumerableElementType(Type type)
    {
        if (type.IsArray)
            return type.GetElementType();

        if (type.IsGenericType &&
            type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
        {
            return type.GetGenericArguments()[0];
        }

        foreach (var iface in type.GetInterfaces())
        {
            if (iface.IsGenericType &&
                iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                return iface.GetGenericArguments()[0];
            }
        }

        return default;
    }

    /// <summary>
    /// Projects a strongly typed query to the specified destination type.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDestination">The destination element type.</typeparam>
    /// <param name="query">The source query to project.</param>
    /// <returns>A queryable sequence containing the projected destination objects.</returns>
    public IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> query)
        where TSource : class
        where TDestination : class
    {
        return ProjectTo<TDestination>(query);
    }

    /// <summary>
    /// Projects a runtime query to the specified destination type using its mapping expression.
    /// </summary>
    /// <typeparam name="TDestination">The destination element type.</typeparam>
    /// <param name="query">The source query to project.</param>
    /// <returns>A queryable sequence containing the projected destination objects.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a mapping profile cannot be found for the source and destination types.
    /// </exception>
    /// <remarks>
    /// The mapping expression is added to the query expression tree and is not compiled
    /// in memory, allowing query providers such as Entity Framework Core to translate
    /// the projection into the underlying data source query.
    /// </remarks>
    public IQueryable<TDestination> ProjectTo<TDestination>(IQueryable query)
        where TDestination : class
    {
        var profile = FindMappingProfile<TDestination>(query.ElementType);

        if (profile?.Expression is null)
        {
            throw new InvalidOperationException($"Mapping profile not found for {query.ElementType.Name} -> {typeof(TDestination).Name}");
        }

        return query.Provider.CreateQuery<TDestination>(
            Expression.Call(
                typeof(Queryable),
                nameof(Queryable.Select),
                [query.ElementType, typeof(TDestination)],
                query.Expression,
                Expression.Quote(profile.Expression)
            )
        );
    }

    /// <summary>
    /// Finds the mapping profile for the specified source type and destination type.
    /// </summary>
    /// <typeparam name="TDestination">The destination type.</typeparam>
    /// <param name="sourceType">The source type.</param>
    /// <returns>The mapping profile information for the requested type pair.</returns>
    private MappingProfileInfo FindMappingProfile<TDestination>(Type sourceType)
        where TDestination : class
    {
        return FindMappingProfile(sourceType, typeof(TDestination));
    }

    /// <summary>
    /// Resolves mapping profile information for a source and destination type pair.
    /// </summary>
    /// <param name="sourceType">The source type.</param>
    /// <param name="destinationType">The destination type.</param>
    /// <returns>The mapping profile information used to perform the mapping.</returns>
    protected abstract MappingProfileInfo FindMappingProfile(Type sourceType, Type destinationType);
}