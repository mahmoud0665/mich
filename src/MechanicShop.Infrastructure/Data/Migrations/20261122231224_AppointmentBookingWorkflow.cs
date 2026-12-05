using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MechanicShop.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentBookingWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DecisionNote",
                table: "AppointmentRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                table: "AppointmentRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "AppointmentRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                table: "AppointmentRequests",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Spot",
                table: "AppointmentRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StartsAtMinute",
                table: "AppointmentRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TechnicianId",
                table: "AppointmentRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WorkOrderId",
                table: "AppointmentRequests",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DecisionNote",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "Spot",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "StartsAtMinute",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "TechnicianId",
                table: "AppointmentRequests");

            migrationBuilder.DropColumn(
                name: "WorkOrderId",
                table: "AppointmentRequests");
        }
    }
}
