using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace OsitoPolar.WorkOrders.Service.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "processed_messages",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    consumer = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    message_key = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    processed_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_processed_messages", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "technician_inventory_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    technician_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "longtext", nullable: false),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    sku = table.Column<string>(type: "longtext", nullable: false),
                    quantity = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    min_quantity = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    unit = table.Column<string>(type: "longtext", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_technician_inventory_items", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "technicians",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    name = table.Column<string>(type: "longtext", nullable: false),
                    specialization = table.Column<string>(type: "longtext", nullable: false),
                    phone = table.Column<string>(type: "longtext", nullable: false),
                    email = table.Column<string>(type: "longtext", nullable: false),
                    rating = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    availability = table.Column<string>(type: "longtext", nullable: false),
                    company_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_technicians", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "work_order_checklist_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    work_order_id = table.Column<int>(type: "int", nullable: false),
                    label = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    done = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    sort_order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_work_order_checklist_items", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "work_orders",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    work_order_number = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    service_request_id = table.Column<int>(type: "int", nullable: true),
                    title = table.Column<string>(type: "longtext", nullable: false),
                    description = table.Column<string>(type: "longtext", nullable: false),
                    issue_details = table.Column<string>(type: "longtext", nullable: false),
                    creation_time = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    status = table.Column<int>(type: "int", nullable: false),
                    priority = table.Column<int>(type: "int", nullable: false),
                    assigned_technician_id = table.Column<int>(type: "int", nullable: true),
                    scheduled_date = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    time_slot = table.Column<string>(type: "longtext", nullable: false),
                    service_address = table.Column<string>(type: "longtext", nullable: false),
                    desired_completion_date = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    actual_completion_date = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    resolution_details = table.Column<string>(type: "longtext", nullable: false),
                    technician_notes = table.Column<string>(type: "longtext", nullable: false),
                    cost = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    customer_feedback_rating = table.Column<int>(type: "int", nullable: true),
                    feedback_submission_date = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    equipment_id = table.Column<int>(type: "int", nullable: false),
                    service_type = table.Column<int>(type: "int", nullable: false),
                    version = table.Column<int>(type: "int", nullable: false),
                    completion_event_published = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetime", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_work_orders", x => x.id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "ux_processed_messages_consumer_key",
                table: "processed_messages",
                columns: new[] { "consumer", "message_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inventory_technician",
                table: "technician_inventory_items",
                column: "technician_id");

            migrationBuilder.CreateIndex(
                name: "ix_technicians_user_id",
                table: "technicians",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_checklist_work_order",
                table: "work_order_checklist_items",
                column: "work_order_id");

            migrationBuilder.CreateIndex(
                name: "i_x_work_orders_work_order_number",
                table: "work_orders",
                column: "work_order_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_work_orders_service_request",
                table: "work_orders",
                column: "service_request_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "processed_messages");

            migrationBuilder.DropTable(
                name: "technician_inventory_items");

            migrationBuilder.DropTable(
                name: "technicians");

            migrationBuilder.DropTable(
                name: "work_order_checklist_items");

            migrationBuilder.DropTable(
                name: "work_orders");
        }
    }
}
