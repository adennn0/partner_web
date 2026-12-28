import json
import os
import unittest
from urllib.parse import parse_qs, urlparse

from playwright.sync_api import sync_playwright, expect


class BrowserFlows(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.playwright = sync_playwright().start()
        cls.browser = cls.playwright.chromium.launch()
        cls.base = os.environ.get("PARTNER_WEB_URL", "http://localhost:5173")

    @classmethod
    def tearDownClass(cls):
        cls.browser.close()
        cls.playwright.stop()

    def setUp(self):
        self.context = self.browser.new_context(locale="en-US", color_scheme="light")
        self.page = self.context.new_page()

    def tearDown(self):
        self.context.close()

    def mock_api(self, signed_in=False):
        goal = {"id": "goal-1", "title": "Read a book", "status": "active", "createdAt": "2026-01-01T00:00:00Z"}
        task = {"id": "task-1", "title": "Read chapter one", "completedAt": None}

        def respond(route):
            path = urlparse(route.request.url).path
            status = 200
            if path == "/api/v1/me":
                data = {"userId": "test-user", "email": "test@example.invalid"}
                if not signed_in:
                    status, data = 401, {}
            elif path == "/api/v1/me/preferences":
                data = {"locale": "en", "theme": "light", "receiveFocusEmotes": True}
            elif path == "/api/v1/me/goal-reminders":
                data = {"enabled": False, "intervalDays": 1, "reminderTime": "18:00:00",
                        "quietStart": "22:00:00", "quietEnd": "08:00:00", "timezone": "UTC", "due": False}
                if route.request.method == "PUT":
                    self.saved_reminder = route.request.post_data_json
                    data.update(self.saved_reminder)
            elif path == "/api/v1/me/product-analytics":
                data = {"enabled": False}
                if route.request.method == "PUT":
                    self.analytics_choice = route.request.post_data_json["enabled"]
                    data["enabled"] = self.analytics_choice
            elif path == "/api/v1/me/profile":
                data = {"displayName": "Test", "bio": None, "languages": ["en"], "timezone": "UTC", "discoverable": True}
            elif path == "/api/v1/connect/preferences":
                data = {"languages": [], "categories": [], "workMode": "any", "level": "unspecified",
                        "desiredLevel": "any", "shareCategories": False,
                        "availability": {"days": 0, "startHour": 9, "endHour": 17}}
                if route.request.method == "PUT":
                    self.saved_matching = route.request.post_data_json
                    data = self.saved_matching
            elif path == "/api/v1/connect/discover":
                data = []
            elif path == "/api/v1/connect/requests":
                data = []
            elif path == "/api/v1/connect/connections":
                data = getattr(self, "connections", [])
            elif path.startswith("/api/v1/connect/conversations/") and path.endswith("/messages"):
                data = []
            elif path == "/api/v1/challenges":
                data = getattr(self, "challenge_items", [])
            elif path.endswith("/invitation/accept") and getattr(self, "challenge_items", None):
                challenge_id = path.split("/")[-3]
                challenge = next(x for x in self.challenge_items if x["id"] == challenge_id)
                challenge["myStatus"] = "accepted"
                self.accepted_invitation = True
                data = challenge
            elif getattr(self, "challenge_items", None) and path == "/api/v1/challenges/challenge-1/cancel":
                self.challenge_items[0]["status"] = "cancelled"
                self.cancelled_challenge = True
                data = self.challenge_items[0]
            elif path == "/api/v1/challenges/challenge-1/progress":
                data = []
            elif path == "/api/v1/challenges/counts":
                data = {"upcoming": 0, "created": 0, "pending": 0, "past": 0}
            elif path == "/api/v1/challenges/achievements":
                data = {"items": [{"challengeId": "challenge-1", "title": "Read together",
                                  "targetValue": 10, "metricUnit": "pages", "awardedAt": "2026-01-01T12:00:00Z"}], "hasMore": False}
            elif path == "/api/v1/activities/counts":
                data = {"discover": len(getattr(self, "activity_items", [])), "joined": 0, "created": len(getattr(self, "activity_items", [])), "requests": 0, "past": 0}
            elif path == "/api/v1/activities":
                if route.request.method == "POST":
                    command = route.request.post_data_json
                    self.created_activity_command = command
                    item = {"id": "activity-1", "title": command["title"], "description": command["description"],
                            "categoryId": command["categoryId"], "format": command["format"],
                            "startsAt": command["startsAt"], "endsAt": command["endsAt"], "timezone": command["timezone"],
                            "city": command["city"], "area": command["area"], "privateJoinDetails": command["privateJoinDetails"],
                            "joinPolicy": command["joinPolicy"], "capacity": command["capacity"], "participantCount": 1,
                            "status": "scheduled", "myStatus": "accepted", "isOwner": True, "canEdit": True,
                            "ownerDisplayName": "Test", "pendingRequests": [], "createdAt": "2026-01-01T00:00:00Z"}
                    self.activity_items = [item]
                    status, data = 201, item
                else:
                    data = {"items": getattr(self, "activity_items", []), "hasMore": False}
            elif getattr(self, "focus_history", False) and path == "/api/v1/focus/rooms":
                data = [{"id": "room-1", "title": "Reading room", "purpose": "Read",
                         "language": "en", "participantCount": 1, "capacity": 4,
                         "joinedByMe": True, "createdByMe": False}]
            elif getattr(self, "focus_history", False) and path == "/api/v1/focus/rooms/room-1/timer":
                data = None
            elif getattr(self, "focus_history", False) and path == "/api/v1/focus/rooms/room-1/participants":
                data = [{"userId": "test-user", "displayName": "Test"}]
            elif getattr(self, "focus_history", False) and path == "/api/v1/focus/rooms/room-1/mute":
                data = {"mutedAt": None}
            elif getattr(self, "focus_history", False) and path == "/api/v1/me/blocks":
                data = []
            elif getattr(self, "focus_history", False) and path == "/api/v1/focus/rooms/room-1/messages":
                if route.request.method == "POST" and getattr(self, "fail_focus_send", False):
                    status, data = 503, {}
                else:
                    params = parse_qs(urlparse(route.request.url).query)
                    history = [{"id": i, "senderId": "other", "senderName": "Reader", "kind": "chat",
                                "content": f"Message {i}", "createdAt": "2026-01-01T12:00:00Z"} for i in range(1, 61)]
                    if "afterId" in params:
                        data = [m for m in history if m["id"] > int(params["afterId"][0])][:50]
                    elif "beforeId" in params:
                        data = [m for m in history if m["id"] < int(params["beforeId"][0])][-50:]
                    else:
                        data = history[-50:]
            elif getattr(self, "simulate_unconfirmed", False) and path == "/api/auth/register":
                data = {}
            elif getattr(self, "simulate_unconfirmed", False) and path == "/api/auth/login":
                status, data = 401, {}
            elif getattr(self, "simulate_unconfirmed", False) and path == "/api/auth/resendConfirmationEmail":
                self.confirmation_resend_requested = route.request.post_data_json["email"]
                data = {}
            elif path == "/api/antiforgery":
                data = {"requestToken": "test"}
            elif path == "/api/v1/goals/dashboard":
                data = {"activeGoalCount": 1, "nextStep": {"goalId": "goal-1", "goalTitle": "Read a book", "taskId": "task-1", "taskTitle": "Read chapter one"}, "recentProgress": []}
            elif path == "/api/v1/goals/categories":
                data = [{"id": "fitness", "parentId": None, "tr": "Spor ve açık hava", "en": "Fitness & outdoors"},
                        {"id": "fitness.running", "parentId": "fitness", "tr": "Koşu", "en": "Running"},
                        {"id": "reading", "parentId": None, "tr": "Okuma", "en": "Reading"},
                        {"id": "reading.books", "parentId": "reading", "tr": "Kitaplar", "en": "Books"}]
            elif path == "/api/v1/goals/category-suggestions":
                if route.request.method == "POST":
                    command = route.request.post_data_json
                    suggestion = {"id": "suggestion-1", "label": command["label"], "parentId": command["parentId"],
                                  "status": "pending", "createdAt": "2026-01-01T00:00:00Z"}
                    self.suggestions = [suggestion]
                    data = suggestion
                else:
                    data = {"items": getattr(self, "suggestions", []), "hasMore": False}
            elif path == "/api/v1/goals/category-suggestions/suggestion-1/withdraw":
                self.suggestions[0]["status"] = "withdrawn"
                data = self.suggestions[0]
            elif path == "/api/v1/goals" and route.request.method == "POST":
                self.created_goal = route.request.post_data_json
                data = {**goal, **self.created_goal}
            elif path == "/api/v1/goals":
                status, data = (200, [goal]) if signed_in else (401, {})
            elif path == "/api/v1/goals/goal-1":
                data = {"goal": goal, "metrics": getattr(self, "metric_items", []), "progress": getattr(self, "metric_progress", [])}
            elif getattr(self, "metric_items", None) and path == "/api/v1/goals/goal-1/progress":
                self.saved_metric_progress = route.request.post_data_json
                self.metric_items[0]["total"] = (self.saved_metric_progress["value"]
                                                 if self.metric_items[0]["type"] == "level" else 1)
                data = {"id": "progress-1"}
            elif path == "/api/v1/goals/goal-1/streak":
                data = {"enabled": False, "days": [1, 2, 3, 4, 5], "weeklyFlex": True, "startsOn": None, "current": 0}
            elif path == "/api/v1/goals/goal-1/tasks":
                data = [task]
            elif path == "/api/v1/goals/goal-1/tasks/task-1/complete":
                task["completedAt"] = "2026-01-01T12:00:00Z"
                data = task
            else:
                status, data = 200, {}
            route.fulfill(status=status, content_type="application/json", body=json.dumps(data))

        self.page.route("**/api/**", respond)

    def test_public_landing_theme_and_registration_dialog(self):
        self.mock_api()
        self.page.goto(self.base)
        expect(self.page.get_by_role("heading", name="You don’t have to do it alone.")).to_be_visible()
        self.page.get_by_role("button", name="Light mode").click()
        expect(self.page.locator("html")).to_have_attribute("data-theme", "dark")
        self.page.get_by_role("button", name="Create account", exact=True).click()
        expect(self.page.get_by_role("dialog")).to_be_visible()
        expect(self.page.get_by_label("Email")).to_be_visible()

    def test_discover_hub_links_to_available_features_and_activities(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#discover")
        expect(self.page.get_by_role("heading", name="Where would you like to start?")).to_be_visible()
        expect(self.page.get_by_role("button", name="Find a partner Meet people with shared interests and goals.")).to_be_visible()
        expect(self.page.locator(".discover-planned").filter(has_text="Groups")).to_contain_text("Planned")
        self.page.get_by_role("button", name="Activities Discover runs, meetups and other activities.").click()
        expect(self.page.get_by_role("heading", name="Activities")).to_be_visible()

    def test_activity_can_be_published_without_inviting_anyone(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#activities")
        self.page.get_by_role("button", name="Create an activity").click()
        dialog = self.page.get_by_role("dialog", name="Create an activity")
        expect(dialog).to_be_visible()
        self.page.keyboard.press("Escape")
        expect(dialog).not_to_be_visible()
        self.page.get_by_role("button", name="Create an activity").click()
        self.page.get_by_label("What are you planning?").fill("Morning run")
        self.page.get_by_label("Choose a category").select_option("fitness.running")
        self.page.get_by_role("dialog").get_by_label("City", exact=True).fill("Ankara")
        self.page.get_by_label("Maximum people (including host)").fill("4")
        self.page.get_by_role("button", name="Publish").click()
        expect(self.page.get_by_role("heading", name="Morning run")).to_be_visible()
        self.assertEqual("Morning run", self.created_activity_command["title"])
        self.assertEqual("fitness.running", self.created_activity_command["categoryId"])
        self.assertEqual(4, self.created_activity_command["capacity"])
        self.assertEqual("inPerson", self.created_activity_command["format"])
        self.page.set_viewport_size({"width": 390, "height": 844})
        self.assertLessEqual(self.page.evaluate("document.documentElement.scrollWidth"), self.page.evaluate("window.innerWidth"))

    def test_unconfirmed_registration_can_resend_confirmation_email(self):
        self.simulate_unconfirmed = True
        self.mock_api()
        self.page.goto(self.base)
        self.page.get_by_role("button", name="Create account", exact=True).click()
        self.page.get_by_label("Email").fill("member@example.test")
        self.page.get_by_label("Password").fill("PartnerPassword123!")
        self.page.get_by_role("button", name="Create account", exact=True).last.click()
        expect(self.page.get_by_role("alert")).to_have_text("Check your email to confirm your account before signing in.")
        resend = self.page.get_by_role("button", name="Resend confirmation email")
        expect(resend).to_be_visible()
        resend.click()
        expect(self.page.get_by_role("alert")).to_have_text("If the address needs confirmation, a new email has been sent.")
        self.assertEqual("member@example.test", self.confirmation_resend_requested)

    def test_dashboard_opens_goal_details_on_narrow_screen(self):
        self.page.set_viewport_size({"width": 390, "height": 844})
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        expect(self.page.get_by_text("Read chapter one", exact=True)).to_be_visible()
        open_goal = self.page.get_by_role("button", name="Open goal")
        open_goal.click()
        dialog = self.page.get_by_role("dialog")
        expect(dialog).to_be_visible()
        expect(dialog.get_by_role("button", name="Close")).to_be_focused()
        self.page.keyboard.press("Escape")
        expect(dialog).to_have_count(0)
        expect(open_goal).to_be_focused()
        open_goal.click()
        dialog = self.page.get_by_role("dialog")
        expect(self.page.get_by_role("heading", name="Next steps")).to_be_visible()
        expect(self.page.get_by_role("button", name="Complete")).to_be_visible()
        self.page.get_by_role("button", name="Complete").click()
        expect(self.page.get_by_text("Completed", exact=True)).to_be_visible()

    def test_goal_category_is_sent_on_creation(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.get_by_role("button", name="New goal", exact=True).click()
        self.page.get_by_label("What would you like to work towards?").fill("Read novels")
        self.page.get_by_label("Category (optional)").select_option("reading.books")
        self.page.get_by_role("button", name="Add goal", exact=True).click()
        expect(self.page.get_by_text("Read novels", exact=True)).to_be_visible()
        self.assertEqual(self.created_goal["categoryId"], "reading.books")

    def test_mobile_navigation_and_goal_search(self):
        self.page.set_viewport_size({"width": 390, "height": 844})
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.get_by_role("button", name="Open menu").click()
        self.page.get_by_role("link", name="My goals").click()
        expect(self.page.get_by_role("heading", name="Goals")).to_be_visible()
        self.page.get_by_label("Search goals").fill("missing")
        expect(self.page.get_by_text("No matching goals")).to_be_visible()
        self.page.get_by_role("button", name="Clear search").click()
        expect(self.page.get_by_role("heading", name="Read a book")).to_be_visible()

    def test_reminder_settings_are_optional_and_saved(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.locator(".topbar").get_by_role("button", name="Settings", exact=True).click()
        self.page.get_by_label("Enable reminders").check()
        self.page.get_by_label("Frequency").select_option("7")
        self.page.get_by_role("button", name="Save reminders").click()
        expect(self.page.get_by_text("Saved.", exact=True)).to_be_visible()
        self.assertTrue(self.saved_reminder["enabled"])
        self.assertEqual(self.saved_reminder["intervalDays"], 7)

    def test_product_analytics_requires_opt_in(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.locator(".topbar").get_by_role("button", name="Settings").click()
        checkbox = self.page.get_by_label("Allow product analytics")
        expect(checkbox).not_to_be_checked()
        checkbox.check()
        self.page.get_by_role("button", name="Save preference").click()
        expect(self.page.get_by_text("Saved.", exact=True)).to_be_visible()
        self.assertTrue(self.analytics_choice)

    def test_matching_preferences_save_optional_schedule_and_level(self):
        self.page.set_viewport_size({"width": 390, "height": 844})
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#people")
        self.page.get_by_role("button", name="Matching preferences").click()
        self.page.get_by_label("Your overall level in the selected activities").select_option("beginner")
        self.page.get_by_label("Preferred partner level").select_option("moreExperienced")
        self.page.get_by_label("Preferred languages").fill("en, tr")
        self.page.get_by_label("Show my selected categories in discovery filters").check()
        self.page.get_by_label("Mon", exact=True).check()
        with self.page.expect_response(lambda r: "/connect/preferences" in r.url and r.request.method == "PUT"):
            self.page.get_by_role("button", name="Save preferences").click()
        self.assertEqual(self.saved_matching["availability"]["days"], 1)
        self.assertEqual(self.saved_matching["desiredLevel"], "moreExperienced")
        self.assertTrue(self.saved_matching["shareCategories"])
        self.assertEqual(self.saved_matching["languages"], ["en", "tr"])

    def test_direct_chat_dialog_traps_keyboard_focus_and_restores_it_on_escape(self):
        self.connections = [{"id": "connection-1", "userId": "other-user", "displayName": "Alex",
                             "bio": "Working on a project", "languages": ["en"],
                             "conversationId": "conversation-1", "connectedAt": "2026-01-01T12:00:00Z"}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#people")
        self.page.get_by_role("button", name="Connections").click()
        message_button = self.page.get_by_role("button", name="Message", exact=True)
        message_button.click()
        dialog = self.page.get_by_role("dialog", name="Chat with Alex")
        expect(dialog).to_be_visible()
        profile_button = dialog.get_by_role("button", name="View profile")
        expect(profile_button).to_be_focused()
        textarea = dialog.get_by_role("textbox", name="Message")
        self.page.keyboard.press("Shift+Tab")
        expect(textarea).to_be_focused()
        self.page.keyboard.press("Tab")
        expect(profile_button).to_be_focused()
        self.page.keyboard.press("Escape")
        expect(dialog).to_have_count(0)
        expect(message_button).to_be_focused()

    def test_focus_chat_loads_earlier_history(self):
        self.focus_history = True
        self.mock_api(signed_in=True)
        self.page.route("**/hubs/focus/**", lambda route: route.abort())
        self.page.goto(self.base + "/#focus")
        expect(self.page.get_by_text("Message 60", exact=True)).to_be_visible()
        self.page.get_by_role("button", name="Load earlier messages").click()
        expect(self.page.get_by_text("Message 1", exact=True)).to_be_attached()
        expect(self.page.get_by_role("button", name="Load earlier messages")).to_have_count(0)

    def test_focus_chat_announces_send_failure_as_an_error(self):
        self.focus_history = True
        self.fail_focus_send = True
        self.mock_api(signed_in=True)
        self.page.route("**/hubs/focus/**", lambda route: route.abort())
        self.page.goto(self.base + "/#focus")
        expect(self.page.get_by_role("log", name="Room chat messages")).to_be_visible()
        self.page.get_by_role("textbox").fill("Hello")
        self.page.get_by_role("button", name="Send", exact=True).click()
        expect(self.page.get_by_role("alert")).to_be_visible()

    def test_category_suggestion_history_and_withdrawal(self):
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#goals")
        self.page.get_by_role("button", name="New goal", exact=True).click()
        self.page.get_by_role("button", name="Suggest a category").click()
        self.page.get_by_label("Category name").fill("Trail running")
        self.page.get_by_role("button", name="Submit suggestion").click()
        expect(self.page.get_by_text("Trail running", exact=True)).to_be_visible()
        self.page.get_by_role("button", name="Withdraw", exact=True).click()
        self.page.get_by_role("button", name="Confirm withdrawal").click()
        expect(self.page.get_by_text("Withdrawn", exact=True)).to_be_visible()

    def test_private_challenge_achievements(self):
        self.page.set_viewport_size({"width": 390, "height": 844})
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#challenges")
        self.page.get_by_role("button", name="My achievements").click()
        expect(self.page.get_by_role("heading", name="Read together")).to_be_visible()
        expect(self.page.get_by_text("10 pages", exact=True)).to_be_visible()
        self.page.get_by_role("button", name="Calendar").click()
        expect(self.page.get_by_role("heading", name="Read together")).to_have_count(0)

    def test_milestone_can_be_marked_without_numeric_input(self):
        self.metric_items = [{"id": "metric-1", "type": "milestone", "unit": "milestone", "targetValue": 1, "total": 0}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.get_by_role("button", name="Open goal").click()
        expect(self.page.get_by_text("Mark this milestone as reached once. It cannot be recorded again.")).to_be_visible()
        with self.page.expect_response(lambda response: response.url.endswith("/api/v1/goals/goal-1/progress")):
            self.page.get_by_role("button", name="Log progress").click()
        expect(self.page.get_by_text("Reached", exact=False).first).to_be_visible()
        expect(self.page.get_by_role("button", name="Log progress")).to_have_count(0)
        self.assertEqual(self.saved_metric_progress["value"], 1)

    def test_level_measurement_shows_current_level_and_replaces_previous(self):
        self.metric_items = [{"id": "metric-1", "type": "level", "unit": "level", "targetValue": 5, "total": 3}]
        self.metric_progress = [{"id": "progress-old", "metricId": "metric-1", "value": 2,
                                 "occurredAt": "2026-01-01T12:00:00Z"}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base)
        self.page.get_by_role("button", name="Open goal").click()
        expect(self.page.get_by_text("Latest level: 3 level / 5 level")).to_be_visible()
        expect(self.page.get_by_text("Latest level: 2 level")).to_be_visible()
        field = self.page.get_by_label("Current level")
        self.assertEqual(field.get_attribute("step"), "1")
        field.fill("4")
        with self.page.expect_response(lambda response: response.url.endswith("/api/v1/goals/goal-1/progress")):
            self.page.get_by_role("button", name="Log progress").click()
        self.assertEqual(self.saved_metric_progress["value"], 4)

    def test_challenge_cancellation_requires_confirmation(self):
        self.challenge_items = [{"id": "challenge-1", "title": "Read together", "type": "group",
                                 "status": "active", "myStatus": "accepted", "canCancel": True,
                                 "capacity": 4, "acceptedCount": 1, "targetValue": 10, "metricUnit": "pages",
                                 "myProgress": 0, "category": "learning", "awarded": False,
                                 "startsAt": "2026-01-01T12:00:00Z", "endsAt": "2027-01-01T12:00:00Z"}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#challenges")
        self.page.get_by_role("button", name="Created", exact=False).click()
        self.page.get_by_role("button", name="Cancel challenge").click()
        expect(self.page.get_by_text("This cancels the challenge for everyone.")).to_be_visible()
        self.assertFalse(getattr(self, "cancelled_challenge", False))
        self.page.get_by_role("button", name="Confirm", exact=True).click()
        expect(self.page.locator(".challenge-card").get_by_text("cancelled", exact=False)).to_be_visible()
        self.assertTrue(self.cancelled_challenge)

    def test_active_invitation_without_late_join_is_explained_in_past(self):
        self.challenge_items = [{"id": "challenge-closed", "title": "Started challenge", "type": "private",
                                 "status": "active", "myStatus": "invited", "canCancel": False,
                                 "capacity": 2, "acceptedCount": 1, "targetValue": 10, "metricUnit": "pages",
                                 "myProgress": 0, "category": "learning", "awarded": False,
                                 "allowLateJoin": False,
                                 "startsAt": "2026-01-01T12:00:00Z", "endsAt": "2027-01-01T12:00:00Z"}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#challenges")
        self.page.get_by_role("button", name="Ended and left").click()
        expect(self.page.get_by_role("heading", name="Started challenge")).to_be_visible()
        expect(self.page.get_by_text("Invitation expired")).to_be_visible()
        expect(self.page.get_by_text("This challenge has started and does not allow late joining. It is no longer accepting participants.")).to_be_visible()
        expect(self.page.get_by_role("button", name="Accept")).to_have_count(0)

    def test_acceptable_invitation_can_be_accepted_and_leaves_pending_list(self):
        from datetime import datetime, timedelta, timezone
        starts = datetime.now(timezone.utc) + timedelta(hours=1)
        ends = starts + timedelta(hours=24)
        self.challenge_items = [{"id": "challenge-late", "title": "Upcoming challenge", "type": "private",
                                 "status": "scheduled", "myStatus": "invited", "canCancel": False,
                                 "capacity": 2, "acceptedCount": 1, "targetValue": 10, "metricUnit": "pages",
                                 "myProgress": 0, "category": "learning", "awarded": False,
                                 "allowLateJoin": True, "startsAt": starts.isoformat(), "endsAt": ends.isoformat()}]
        self.mock_api(signed_in=True)
        self.page.goto(self.base + "/#challenges")
        self.page.get_by_role("button", name="Invitations").click()
        expect(self.page.get_by_role("heading", name="Upcoming challenge")).to_be_visible()
        with self.page.expect_response(lambda response: response.url.endswith("/challenge-late/invitation/accept")):
            self.page.get_by_role("button", name="Accept").click()
        self.assertTrue(self.accepted_invitation)
        expect(self.page.get_by_role("heading", name="Upcoming challenge")).to_have_count(0)
        expect(self.page.get_by_role("button", name="Accept")).to_have_count(0)


if __name__ == "__main__":
    unittest.main()
