using Borealis.Vulkan.Bindings;

namespace Borealis.Vulkan;

public sealed unsafe partial class Device
{
    // Same attachment formats, sample counts and subpass mapping are compatible
    // even if load/store ops differ. All transitions remain explicit.
    internal static VkLegacyAttachment KeplerAttachment(VkFormat format, uint samples,
        int load, int store, bool depth = false, bool stencil = false)
    {
        var layout = depth ? VkImageLayout.DepthStencilAttachmentOptimal : VkImageLayout.ColorAttachmentOptimal;
        return new()
        {
            format = format, samples = samples, loadOp = load, storeOp = store,
            stencilLoadOp = stencil ? load : 2, stencilStoreOp = stencil ? store : 1,
            initialLayout = layout, finalLayout = layout
        };
    }

    internal ulong CreateKeplerPass(ReadOnlySpan<VkLegacyAttachment> colors, VkLegacyAttachment* depth)
    {
        if (!KeplerComputeProbe) throw new InvalidOperationException("Not in Kepler mode");
        if (colors.Length > 8) throw new ArgumentException("Kepler supports at most eight color attachments");
        int count = colors.Length + (depth != null ? 1 : 0);
        var attachments = stackalloc VkLegacyAttachment[Math.Max(count, 1)];
        var refs = stackalloc VkLegacyAttachmentRef[Math.Max(colors.Length, 1)];
        for (int i = 0; i < colors.Length; i++)
        {
            attachments[i] = colors[i];
            refs[i] = new() { attachment = (uint)i, layout = VkImageLayout.ColorAttachmentOptimal };
        }
        if (depth != null) attachments[colors.Length] = *depth;
        var depthRef = new VkLegacyAttachmentRef { attachment = (uint)colors.Length, layout = VkImageLayout.DepthStencilAttachmentOptimal };
        var subpass = new VkLegacySubpass
        {
            pipelineBindPoint = Bindings.Vk.BindPointGraphics, colorAttachmentCount = (uint)colors.Length,
            pColorAttachments = colors.Length == 0 ? null : refs, pDepthStencilAttachment = depth != null ? &depthRef : null
        };
        var ci = new VkLegacyRenderPassCreateInfo
        {
            sType = VkStructureType.RenderPassCreateInfo, attachmentCount = (uint)count,
            pAttachments = count == 0 ? null : attachments, subpassCount = 1, pSubpasses = &subpass
        };
        ulong pass = 0;
        Vk.vkCreateRenderPass(Vk.Device, &ci, null, &pass).Check("vkCreateRenderPass (Kepler)");
        return pass;
    }
}
