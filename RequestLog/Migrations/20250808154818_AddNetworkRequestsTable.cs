using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RequestLog.Migrations
{
    /// <inheritdoc />
    public partial class AddNetworkRequestsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElementInfos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TagName = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    ElementId = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ClassName = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    TextContent = table.Column<string>(type: "TEXT", nullable: false),
                    CssSelector = table.Column<string>(type: "TEXT", nullable: false),
                    XPath = table.Column<string>(type: "TEXT", nullable: false),
                    AttributesJson = table.Column<string>(type: "TEXT", nullable: false),
                    PositionX = table.Column<int>(type: "INTEGER", nullable: true),
                    PositionY = table.Column<int>(type: "INTEGER", nullable: true),
                    Hash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElementInfos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecordingSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    StartTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    BaseUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ActionCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecordingSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NetworkRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Method = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    StatusCode = table.Column<int>(type: "INTEGER", nullable: false),
                    StatusText = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RequestHeaders = table.Column<string>(type: "TEXT", nullable: false),
                    ResponseHeaders = table.Column<string>(type: "TEXT", nullable: false),
                    RequestBody = table.Column<string>(type: "TEXT", nullable: false),
                    ResponseBody = table.Column<string>(type: "TEXT", nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ContentLength = table.Column<long>(type: "INTEGER", nullable: false),
                    Duration = table.Column<int>(type: "INTEGER", nullable: false),
                    InitiatorType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NetworkRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NetworkRequests_RecordingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "RecordingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RecordedActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ActionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    PageTitle = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    SequenceOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    ElementInfoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecordedActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecordedActions_ElementInfos_ElementInfoId",
                        column: x => x.ElementInfoId,
                        principalTable: "ElementInfos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RecordedActions_RecordingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "RecordingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ElementInfos_Hash",
                table: "ElementInfos",
                column: "Hash");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkRequests_Method",
                table: "NetworkRequests",
                column: "Method");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkRequests_SessionId",
                table: "NetworkRequests",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkRequests_StatusCode",
                table: "NetworkRequests",
                column: "StatusCode");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkRequests_Timestamp",
                table: "NetworkRequests",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_RecordedActions_ElementInfoId",
                table: "RecordedActions",
                column: "ElementInfoId");

            migrationBuilder.CreateIndex(
                name: "IX_RecordedActions_SequenceOrder",
                table: "RecordedActions",
                column: "SequenceOrder");

            migrationBuilder.CreateIndex(
                name: "IX_RecordedActions_SessionId",
                table: "RecordedActions",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_RecordedActions_Timestamp",
                table: "RecordedActions",
                column: "Timestamp");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NetworkRequests");

            migrationBuilder.DropTable(
                name: "RecordedActions");

            migrationBuilder.DropTable(
                name: "ElementInfos");

            migrationBuilder.DropTable(
                name: "RecordingSessions");
        }
    }
}
