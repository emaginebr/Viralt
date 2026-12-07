using HotChocolate.Types;
using Viralt.Domain.Models;

namespace Viralt.GraphQL.Types;

/// <summary>
/// A participant's completion as seen by <c>myEntries(token)</c> (feature 009, research R12):
/// <c>status</c> (1 approved, 2 pending, 3 rejected) and <c>rejectionReason</c> are exposed so the
/// participant sees the state of a submission. The private storage key (<c>fileKey</c>), the
/// detected type (<c>fileContentType</c>) and the survey snapshot (<c>answerData</c>) are never
/// part of the schema.
/// </summary>
public class ClientEntryType : ObjectType<ClientEntry>
{
    protected override void Configure(IObjectTypeDescriptor<ClientEntry> descriptor)
    {
        descriptor.BindFieldsImplicitly();

        descriptor.Ignore(e => e.FileKey);
        descriptor.Ignore(e => e.FileContentType);
        descriptor.Ignore(e => e.AnswerData);

        descriptor.Field(e => e.Status).Type<NonNullType<IntType>>();
        descriptor.Field(e => e.RejectionReason).Type<StringType>();
        descriptor.Field(e => e.ReviewedAt).Type<DateTimeType>();
    }
}
