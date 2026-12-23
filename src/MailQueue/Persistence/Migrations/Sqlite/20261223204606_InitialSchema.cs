using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Our.Umbraco.MailQueue.Persistence.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mailQueueEmailHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    EmailType = table.Column<string>(type: "TEXT", nullable: false),
                    FromAddress = table.Column<string>(type: "TEXT", nullable: true),
                    ToAddresses = table.Column<string>(type: "TEXT", nullable: false),
                    CcAddresses = table.Column<string>(type: "TEXT", nullable: true),
                    BccAddresses = table.Column<string>(type: "TEXT", nullable: true),
                    ReplyToAddresses = table.Column<string>(type: "TEXT", nullable: true),
                    Subject = table.Column<string>(type: "TEXT", nullable: false),
                    Body = table.Column<string>(type: "TEXT", nullable: false),
                    IsBodyHtml = table.Column<bool>(type: "INTEGER", nullable: false),
                    EnableNotification = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextAttemptUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                    LastAttemptUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", nullable: true),
                    SentUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LeasedUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LeaseId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mailQueueEmailHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "mailQueueEmailAttachment",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EmailId = table.Column<long>(type: "INTEGER", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    Content = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mailQueueEmailAttachment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_mailQueueEmailAttachment_mailQueueEmailHistory_EmailId",
                        column: x => x.EmailId,
                        principalTable: "mailQueueEmailHistory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mailQueueEmailAttachment_EmailId",
                table: "mailQueueEmailAttachment",
                column: "EmailId");

            migrationBuilder.CreateIndex(
                name: "IX_mailQueueEmailHistory_Status_NextAttemptUtc",
                table: "mailQueueEmailHistory",
                columns: new[] { "Status", "NextAttemptUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_mailQueueEmailHistory_Status_SentUtc",
                table: "mailQueueEmailHistory",
                columns: new[] { "Status", "SentUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mailQueueEmailAttachment");

            migrationBuilder.DropTable(
                name: "mailQueueEmailHistory");
        }
    }
}
