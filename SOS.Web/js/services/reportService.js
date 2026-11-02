import { reportApi } from "../api/reportApi.js";
export const reportService = {
  async submit({ targetType, targetId, reason, image = null }) {
    const text = reason?.trim() || "";
    if (!["checkpoint", "dangerous_route", "danger_zone", "sos", "comment"].includes(targetType) || !targetId)
      throw new Error("Select an item to report.");
    if (!text || text.length > 1000) throw new Error("Report reason must contain between 1 and 1000 characters.");
    if (image && targetType === "comment") throw new Error("Comment reports do not accept an image.");
    if (image && (!['image/jpeg', 'image/png'].includes(image.type) || !image.size || image.size > 5 * 1024 * 1024))
      throw new Error("Choose a JPG or PNG image no larger than 5 MB.");
    const form = new FormData();
    form.set("targetType", targetType); form.set("targetId", targetId); form.set("reason", text);
    if (image) form.set("image", image);
    const response = await reportApi.submit(form);
    if (response?.success !== true || !response.data) throw new Error(response?.message || "Unable to submit the report.");
    return response.data;
  },
};
