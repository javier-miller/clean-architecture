# Open Questions And Follow-Ups

## Repository Registration

Concrete repositories are still registered explicitly through `AddRepository<TService, TImplementation, TEntity, TDbContext>`. Consider whether the package should also expose a default generic repository registration helper for consumers that do not need custom repository types.

## Specification Pattern

`ISpecification<TEntity>.Apply(IQueryable<TEntity>)` lives in `Application`. This avoids EF Core references in Application but still exposes query-provider semantics. Consider whether this is acceptable or whether query specifications should be more provider-neutral.

## NuGet Metadata

The projects are packable but have minimal NuGet metadata. Consider adding package id, description, authors, repository URL, license/readme, and symbol package configuration if these packages are meant to be shared broadly.

## Tests

- `IDomainEvent` does not depend on MediatR.
- pipeline YAML references the same package output path for pack, push, and artifact publication.
