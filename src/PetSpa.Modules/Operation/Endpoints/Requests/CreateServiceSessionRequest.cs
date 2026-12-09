// Định nghĩa dữ liệu gửi lên khi tạo phiên dịch vụ.
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;
using System.Collections.Generic;
using System.Text;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record CreateServiceSessionRequest(
        long BookingDetailId,
        long RoomId,
        DateTime? ExpectedStartAt,
        DateTime? ExpectedFinishAt
        );
}
