namespace MngOperations.Application.Models;

public sealed class PmProjectRow
{
    public string? __dataId { get; set; }
    public string? code { get; set; }
    public string? name { get; set; }
    public string? description { get; set; }
    public string? status { get; set; }
    public DateTime? plannedStart { get; set; }
    public DateTime? plannedFinish { get; set; }
    public DateTime? actualStart { get; set; }
    public DateTime? actualFinish { get; set; }
    public DateTime? baselineSetAt { get; set; }
    public string? baselineSetBy { get; set; }
    public string? baselineNote { get; set; }
    public string? diFolderId { get; set; }
    public string? workspaceId { get; set; }
    public string? meetingWorkspaceId { get; set; }
    public string? deliveryWorkspaceId { get; set; }
    public List<string>? deliveryWorkspaceIds { get; set; }
}

public sealed class PmWbsRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? parentId { get; set; }
    public string? kind { get; set; }
    public string? name { get; set; }
    public string? wbsCode { get; set; }
    public int? sortOrder { get; set; }
    public DateTime? plannedStart { get; set; }
    public DateTime? plannedFinish { get; set; }
    public DateTime? actualStart { get; set; }
    public DateTime? actualFinish { get; set; }
    public DateTime? baselineStart { get; set; }
    public DateTime? baselineFinish { get; set; }
    public double? weight { get; set; }
    public double? percentComplete { get; set; }
    public string? workItemId { get; set; }
}

public sealed class PmDependencyRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? predecessorId { get; set; }
    public string? successorId { get; set; }
    public string? type { get; set; }
    public double? lagDays { get; set; }
}

public sealed class PmDecisionRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? title { get; set; }
    public string? body { get; set; }
    public string? kind { get; set; }
    public string? status { get; set; }
    public DateTime? decidedAt { get; set; }
    public string? decidedBy { get; set; }
    public string? documentId { get; set; }
    public List<string>? wbsIds { get; set; }
    public List<string>? workItemIds { get; set; }
    public List<string>? resourceIds { get; set; }
}

public sealed class PmProjectPackRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? packCode { get; set; }
    public string? version { get; set; }
    public DateTime? appliedAt { get; set; }
    public string? appliedBy { get; set; }
}

public sealed class PmStageGateRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? wbsId { get; set; }
    public int? sortOrder { get; set; }
    public string? status { get; set; }
    public List<string>? criteria { get; set; }
    public List<string>? satisfied { get; set; }
    public string? note { get; set; }
    public DateTime? decidedAt { get; set; }
    public string? decidedBy { get; set; }
    public List<string>? resourceIds { get; set; }
    public string? decisionId { get; set; }
}

public sealed class PmRaidItemRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? kind { get; set; }
    public string? title { get; set; }
    public string? body { get; set; }
    public string? status { get; set; }
    public string? impact { get; set; }
    public string? likelihood { get; set; }
    public string? response { get; set; }
    public string? owner { get; set; }
    public DateTime? dueDate { get; set; }
    public List<string>? wbsIds { get; set; }
    public List<string>? workItemIds { get; set; }
    public List<string>? resourceIds { get; set; }
    public DateTime? closedAt { get; set; }
    public string? closedBy { get; set; }
}

public sealed class PmResourceAssignmentRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? wbsId { get; set; }
    public string? personId { get; set; }
    public string? name { get; set; }
    public string? role { get; set; }
    public double? plannedHours { get; set; }
    public DateTime? start { get; set; }
    public DateTime? finish { get; set; }
}

public sealed class PmBudgetLineRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? wbsId { get; set; }
    public string? category { get; set; }
    public string? name { get; set; }
    public double? plannedAmount { get; set; }
    public double? actualAmount { get; set; }
    public string? currency { get; set; }
    public string? note { get; set; }
}

public sealed class PmAcknowledgementRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? resourceId { get; set; }
    public string? title { get; set; }
    public string? versionLabel { get; set; }
    public string? personName { get; set; }
    public string? personId { get; set; }
    public string? wbsId { get; set; }
    public string? status { get; set; }
    public DateTime? dueDate { get; set; }
    public string? note { get; set; }
    public DateTime? acknowledgedAt { get; set; }
    public string? acknowledgedBy { get; set; }
}

public sealed class PmObligationRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? title { get; set; }
    public string? clauseRef { get; set; }
    public string? sourceResourceId { get; set; }
    public string? wbsId { get; set; }
    public string? workItemId { get; set; }
    public string? evidenceResourceId { get; set; }
    public string? status { get; set; }
    public DateTime? dueDate { get; set; }
    public string? note { get; set; }
    public DateTime? closedAt { get; set; }
    public string? closedBy { get; set; }
}

public sealed class PmAuditPackRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? kind { get; set; }
    public string? wbsId { get; set; }
    public string? status { get; set; }
    public DateTime? dueDate { get; set; }
    public List<string>? resourceIds { get; set; }
    public string? recipient { get; set; }
    public string? note { get; set; }
    public DateTime? issuedAt { get; set; }
    public string? issuedBy { get; set; }
}

public sealed class PmMeetingRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public DateTime? heldAt { get; set; }
    public DateTime? startAt { get; set; }
    public DateTime? endAt { get; set; }
    public string? status { get; set; }
    public string? minutesResourceId { get; set; }
    public string? agendaResourceId { get; set; }
    public string? wbsId { get; set; }
    public string? attendees { get; set; }
    public string? note { get; set; }
    public string? location { get; set; }
    public string? meetingUrl { get; set; }
    public string? agenda { get; set; }
    public string? cancelReason { get; set; }
    public string? seriesId { get; set; }
    public DateTime? occurrenceDate { get; set; }
    public double? detached { get; set; }
}

public sealed class PmMeetingSeriesRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? wbsId { get; set; }
    public double? weekday { get; set; }
    public string? startTime { get; set; }
    public double? durationMinutes { get; set; }
    public DateTime? anchorStart { get; set; }
    public DateTime? until { get; set; }
    public string? location { get; set; }
    public string? meetingUrl { get; set; }
    public string? attendees { get; set; }
    public string? agenda { get; set; }
    public string? note { get; set; }
}

public sealed class PmMeetingActionTarget
{
    public string? kind { get; set; }
    public string? userId { get; set; }
    public string? personId { get; set; }
    public string? organization { get; set; }
    public string? name { get; set; }
}

public sealed class PmMeetingActionRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? meetingId { get; set; }
    public string? title { get; set; }
    public string? code { get; set; }
    public List<PmMeetingActionTarget>? targets { get; set; }
    public List<string>? targetKeys { get; set; }
    public string? ownerName { get; set; }
    public string? ownerKind { get; set; }
    public string? ownerUserId { get; set; }
    public string? ownerPersonId { get; set; }
    public DateTime? dueDate { get; set; }
    public string? status { get; set; }
    public string? workItemId { get; set; }
    public string? wbsId { get; set; }
    public string? note { get; set; }
    public DateTime? closedAt { get; set; }
    public string? closedBy { get; set; }
}

public sealed class PmMeetingPersonRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? organization { get; set; }
    public string? email { get; set; }
    public string? note { get; set; }
    public string? userId { get; set; }
}

public sealed class PmMeetingAttendanceRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? meetingId { get; set; }
    public string? kind { get; set; }
    public string? userId { get; set; }
    public string? personId { get; set; }
    public string? displayName { get; set; }
    public string? presence { get; set; }
    public double? expected { get; set; }
    public double? attended { get; set; }
}

public sealed class PmStakeholderRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? organization { get; set; }
    public string? kind { get; set; }
    public string? email { get; set; }
    public string? wbsId { get; set; }
    public string? status { get; set; }
    public DateTime? accessUntil { get; set; }
    public List<string>? resourceIds { get; set; }
    public string? note { get; set; }
    public DateTime? revokedAt { get; set; }
    public string? revokedBy { get; set; }
}

public sealed class PmProcessMapRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? kind { get; set; }
    public string? resourceId { get; set; }
    public string? wbsId { get; set; }
    public string? status { get; set; }
    public string? note { get; set; }
    public DateTime? currentAt { get; set; }
    public string? currentBy { get; set; }
    public DateTime? supersededAt { get; set; }
    public string? supersededBy { get; set; }
}

public sealed class PmPaymentTermsRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public double? baseAmount { get; set; }
    public string? currency { get; set; }
    public double? penaltyCapPercent { get; set; }
}

public sealed class PmPaymentSliceRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? name { get; set; }
    public string? kind { get; set; }
    public double? percent { get; set; }
    public string? cadence { get; set; }
    public double? installmentCount { get; set; }
    public double? intervalMonths { get; set; }
    public double? unitPrice { get; set; }
    public string? gateId { get; set; }
    public string? wbsId { get; set; }
    public string? budgetLineId { get; set; }
    public DateTime? anchorDate { get; set; }
    public double? sortOrder { get; set; }
    public string? note { get; set; }
}

public sealed class PmProgressClaimRow
{
    public string? __dataId { get; set; }
    public string? projectId { get; set; }
    public string? sliceId { get; set; }
    public double? sequence { get; set; }
    public string? periodLabel { get; set; }
    public DateTime? dueDate { get; set; }
    public double? claimedAmount { get; set; }
    public double? acceptedAmount { get; set; }
    public double? deduction { get; set; }
    public double? adjustmentAmount { get; set; }
    public double? quantity { get; set; }
    public string? status { get; set; }
    public List<string>? resourceIds { get; set; }
    public string? note { get; set; }
}
