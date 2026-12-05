using System.Text.Json.Serialization;

namespace Suwstocks.Server.Sharing;

[JsonConverter(typeof(JsonStringEnumConverter<ShareRefusal>))]
internal enum ShareRefusal
{
    [JsonStringEnumMemberName("share.noteNotFound")]
    NoteNotFound,

    [JsonStringEnumMemberName("share.channelNotFound")]
    ChannelNotFound,

    [JsonStringEnumMemberName("share.integrationNotConfigured")]
    IntegrationNotConfigured,

    [JsonStringEnumMemberName("share.serviceUnavailable")]
    ServiceUnavailable,
}
